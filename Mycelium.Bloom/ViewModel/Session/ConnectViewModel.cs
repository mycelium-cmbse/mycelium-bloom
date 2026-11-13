// ------------------------------------------------------------------------------------------------
// <copyright file="ConnectViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Session
{
    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.SDK.REST;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Holds the start page: the typed server address, the connection command and its outcome. An address that is not an
    /// absolute http or https address is refused before any request, and an error stays shown until the address changes.
    /// </summary>
    public sealed class ConnectViewModel : DisposableViewModel, IConnectViewModel
    {
        /// <summary>
        /// The error returned for an address that is not an absolute http or https address, or that carries a user name or a
        /// password, which the request would send to the server.
        /// </summary>
        private static readonly Error InvalidAddress = Error.Validation(ErrorCodes.Validation, "Enter the full address of the server, starting with http:// or https://, without a user name or a password.");

        /// <summary>
        /// The session that opens the connection.
        /// </summary>
        private readonly ISessionService sessionService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectViewModel" /> class.
        /// </summary>
        /// <param name="sessionService">The session that opens the connection.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="sessionService" /> is <see langword="null" />.</exception>
        public ConnectViewModel(ISessionService sessionService)
        {
            ArgumentNullException.ThrowIfNull(sessionService);

            this.sessionService = sessionService;
            this.SetConnection(sessionService.ServerAddress);
            this.ServerAddress = sessionService.ServerAddress?.ToString() ?? string.Empty;

            var canConnect = this.WhenAnyValue(model => model.ServerAddress, model => model.IsBusy, (address, busy) => !busy && !string.IsNullOrWhiteSpace(address));
            this.Connect = ReactiveCommand.CreateFromTask(this.ConnectAsync, canConnect);

            this.Disposables.AddRange([
                this.Connect,
                this.Connect.IsExecuting.Subscribe(isExecuting => this.IsBusy = isExecuting),
                this.Connect.CanExecute.Subscribe(canExecute => this.CanConnect = canExecute),
                this.Connect.ThrownExceptions.Subscribe(_ => this.SetConnection(sessionService.ServerAddress)),
                this.WhenAnyValue(model => model.Errors).Subscribe(this.SplitErrors),
                this.WhenAnyValue(model => model.ServerAddress).Skip(1).Subscribe(_ => this.Errors = [])
            ]);
        }

        /// <summary>
        /// Gets or sets the address of the server, as the user types it.
        /// </summary>
        public string ServerAddress
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that opens the connection to the typed address, and gives whether the connection is open.
        /// </summary>
        public ReactiveCommand<RxVoid, bool> Connect { get; }

        /// <summary>
        /// Gets a value indicating whether a connection is being opened.
        /// </summary>
        public bool IsBusy
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the errors of the last attempt: an address that is not valid, or a server that cannot be reached.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets a value indicating whether <see cref="Connect" /> can run: an address is typed and no attempt is under way.
        /// </summary>
        public bool CanConnect
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that refuse the typed address.
        /// </summary>
        public IReadOnlyList<string> AddressErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that come from the server.
        /// </summary>
        public IReadOnlyList<string> ServerErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets a value indicating whether a connection is open, so that the page can leave for the Home page.
        /// </summary>
        public bool IsConnected
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the base path that names the connected server, <c>/{server segment}/</c>, or <see langword="null" /> when no
        /// connection is open.
        /// </summary>
        public string ServerBasePath
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Shows a server that could not be opened from the address of a page: its address is filled in and the server is
        /// reported as unreachable, as after a failed attempt.
        /// </summary>
        /// <param name="server">The server that could not be opened.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="server" /> is <see langword="null" />.</exception>
        public void ShowUnreachable(Uri server)
        {
            ArgumentNullException.ThrowIfNull(server);

            this.ServerAddress = server.AbsoluteUri;
            this.Errors = [SessionErrors.Unavailable()];
        }

        /// <summary>
        /// Opens the connection to the typed address, or refuses an address that is not an absolute http or https address.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>Whether the connection is open.</returns>
        private async Task<bool> ConnectAsync(CancellationToken cancellationToken)
        {
            if (!Uri.TryReadServerAddress(this.ServerAddress, out var address))
            {
                this.Errors = [InvalidAddress];
                return false;
            }

            var result = await this.sessionService.OpenAsync(address, cancellationToken);
            this.Errors = result.IsError ? result.Errors : [];
            this.SetConnection(result.IsError ? null : address);
            return this.IsConnected;
        }

        /// <summary>
        /// Sets whether a connection is open, and the base path that names its server.
        /// </summary>
        /// <param name="server">The connected server, or <see langword="null" /> when no connection is open.</param>
        private void SetConnection(Uri server)
        {
            this.IsConnected = server is not null;
            this.ServerBasePath = server is null ? null : $"/{server.ServerSegment}/";
        }

        /// <summary>
        /// Splits the errors of the last attempt into the refusals of the typed address and the failures of the server.
        /// </summary>
        /// <param name="errors">The errors of the last attempt.</param>
        private void SplitErrors(IReadOnlyList<Error> errors)
        {
            this.AddressErrors = [.. errors.Where(error => error.Type == ErrorType.Validation).Select(error => error.Description)];
            this.ServerErrors = [.. errors.Where(error => error.Type != ErrorType.Validation).Select(error => error.Description)];
        }
    }
}
