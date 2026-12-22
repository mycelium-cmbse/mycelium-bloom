// ------------------------------------------------------------------------------------------------
// <copyright file="ServerSessionGateViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Session
{
    using Mycelium.SDK.REST;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Holds the gate that opens the server named by the address of a page before the page is shown. The server is read
    /// from the first segment of the base address; a segment that names no server lets the pages through at once.
    /// </summary>
    public sealed class ServerSessionGateViewModel : DisposableViewModel, IServerSessionGateViewModel
    {
        /// <summary>
        /// The session that opens the connection.
        /// </summary>
        private readonly ISessionService sessionService;

        /// <summary>
        /// The server that the base segment names, or <see langword="null" /> when it names none.
        /// </summary>
        private Uri server;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerSessionGateViewModel" /> class.
        /// </summary>
        /// <param name="sessionService">The session that opens the connection.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="sessionService" /> is <see langword="null" />.</exception>
        public ServerSessionGateViewModel(ISessionService sessionService)
        {
            ArgumentNullException.ThrowIfNull(sessionService);

            this.sessionService = sessionService;
            this.Open = ReactiveCommand.CreateFromTask(this.OpenAsync);

            this.Disposables.AddRange([
                this.Open,
                this.Open.ThrownExceptions.Subscribe(_ => this.ShowsPages = false),
                this.WhenAnyValue(model => model.BaseSegment).Subscribe(this.ReadServer)
            ]);
        }

        /// <summary>
        /// Gets or sets the first segment of the base address, which names the server when the address works on one.
        /// </summary>
        public string BaseSegment
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether the pages can be shown: the address names no server, or the session holds a
        /// connection to the server it names.
        /// </summary>
        public bool ShowsPages
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the host, and port when it is not the default one, of the server that the address names, or
        /// <see langword="null" /> when it names none.
        /// </summary>
        public string ServerName
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that opens the connection to the server of the address, and gives whether the pages can be shown.
        /// It is the only place where the start page and a shared link open a connection.
        /// </summary>
        public ReactiveCommand<RxVoid, bool> Open { get; }

        /// <summary>
        /// Reads the server that the base segment names, and whether the session already holds a connection to it.
        /// </summary>
        /// <param name="segment">The first segment of the base address.</param>
        private void ReadServer(string segment)
        {
            this.server = Uri.TryReadServerSegment(segment, out var address) ? address : null;
            this.ServerName = this.server?.Authority;
            this.ShowsPages = this.server is null || this.server == this.sessionService.ServerAddress;
        }

        /// <summary>
        /// Opens the connection to the server of the address, unless the pages can already be shown.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>Whether the pages can be shown.</returns>
        private async Task<bool> OpenAsync(CancellationToken cancellationToken)
        {
            if (!this.ShowsPages)
            {
                var result = await this.sessionService.OpenAsync(this.server, cancellationToken);
                this.ShowsPages = !result.IsError;
            }

            return this.ShowsPages;
        }
    }
}
