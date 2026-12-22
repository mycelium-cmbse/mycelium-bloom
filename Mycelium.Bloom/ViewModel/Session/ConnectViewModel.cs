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
    /// Holds the start page: the typed server address, the command that accepts it and its outcome. An address that is not an
    /// absolute http or https address is refused, and an error stays shown until the address changes. Connect only checks the
    /// address: the page then loads the Home page of that server in a new circuit, as the base address of a circuit is fixed,
    /// and the gate there opens the connection once.
    /// </summary>
    public sealed class ConnectViewModel : DisposableViewModel, IConnectViewModel
    {
        /// <summary>
        /// The error returned for an address that is not an absolute http or https address, or that carries a user name or a
        /// password, which the request would send to the server.
        /// </summary>
        private static readonly Error InvalidAddress = Error.Validation(ErrorCodes.Validation, "Enter the full address of the server, starting with http:// or https://, without a user name or a password.");

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectViewModel" /> class.
        /// </summary>
        /// <param name="sessionService">The session of the circuit, which tells whether it already holds a connection.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="sessionService" /> is <see langword="null" />.</exception>
        public ConnectViewModel(ISessionService sessionService)
        {
            ArgumentNullException.ThrowIfNull(sessionService);

            this.IsConnected = sessionService.ServerAddress is not null;
            this.ServerBasePath = GetServerBasePath(sessionService.ServerAddress);
            this.ServerAddress = sessionService.ServerAddress?.ToString() ?? string.Empty;

            var canConnect = this.WhenAnyValue(model => model.ServerAddress, address => !string.IsNullOrWhiteSpace(address));
            this.Connect = ReactiveCommand.Create(this.AcceptAddress, canConnect);

            this.Disposables.AddRange([
                this.Connect,
                this.Connect.CanExecute.Subscribe(canExecute => this.CanConnect = canExecute),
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
        /// Gets the command that accepts the typed address as the server to open, and gives whether it is accepted.
        /// </summary>
        public ReactiveCommand<RxVoid, bool> Connect { get; }

        /// <summary>
        /// Gets the errors of the start page: an address that <see cref="Connect" /> refused, or a server that the gate of its
        /// page could not open, shown through <see cref="ShowUnreachable" />.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets a value indicating whether <see cref="Connect" /> can run: an address is typed.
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
        /// Gets the descriptions of the <see cref="Errors" /> that report a server the gate of its page could not open.
        /// </summary>
        public IReadOnlyList<string> ServerErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets a value indicating whether the circuit already holds a connection, so that the page leaves for the Home page at
        /// once; <see cref="Connect" /> does not change it.
        /// </summary>
        public bool IsConnected
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the base path that names the connected or accepted server, <c>/{server segment}/</c>, or <see langword="null" /> when
        /// there is none.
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
        /// Accepts the typed address as the server to open, or refuses an address that is not an absolute http or https address.
        /// The connection is not opened here: the page of that server loads in a new circuit, whose gate opens it once.
        /// </summary>
        /// <returns>Whether the address is accepted.</returns>
        private bool AcceptAddress()
        {
            if (!Uri.TryReadServerAddress(this.ServerAddress, out var address))
            {
                this.Errors = [InvalidAddress];
                return false;
            }

            this.Errors = [];
            this.ServerBasePath = GetServerBasePath(address);
            return true;
        }

        /// <summary>
        /// Gets the base path that names a server, so that every page under it works on that server.
        /// </summary>
        /// <param name="server">The server.</param>
        /// <returns>The base path <c>/{server segment}/</c>, or <see langword="null" /> when there is no server.</returns>
        private static string GetServerBasePath(Uri server)
        {
            return server is null ? null : $"/{server.ServerSegment}/";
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
