// ------------------------------------------------------------------------------------------------
// <copyright file="IConnectViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Session
{
    using System.ComponentModel;

    using ErrorOr;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Defines the start page, where the user names the server to connect to.
    /// </summary>
    public interface IConnectViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets or sets the address of the server, as the user types it.
        /// </summary>
        string ServerAddress { get; set; }

        /// <summary>
        /// Gets the command that opens the connection to the typed address, and gives whether the connection is open.
        /// </summary>
        ReactiveCommand<RxVoid, bool> Connect { get; }

        /// <summary>
        /// Gets a value indicating whether <see cref="Connect" /> can run: an address is typed and no attempt is under way.
        /// </summary>
        bool CanConnect { get; }

        /// <summary>
        /// Gets a value indicating whether a connection is being opened.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors of the last attempt: an address that is not valid, or a server that cannot be reached.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that refuse the typed address.
        /// </summary>
        IReadOnlyList<string> AddressErrors { get; }

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that come from the server.
        /// </summary>
        IReadOnlyList<string> ServerErrors { get; }

        /// <summary>
        /// Gets a value indicating whether a connection is open, so that the page can leave for the Home page.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Gets the base path that names the connected server, <c>/{server segment}/</c>, or <see langword="null" /> when no
        /// connection is open.
        /// </summary>
        string ServerBasePath { get; }

        /// <summary>
        /// Shows a server that could not be opened from the address of a page: its address is filled in and the server is
        /// reported as unreachable, as after a failed attempt.
        /// </summary>
        /// <param name="server">The server that could not be opened.</param>
        void ShowUnreachable(Uri server);
    }
}
