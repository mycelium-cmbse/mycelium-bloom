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
        /// Gets the command that accepts the typed address as the server to open, and gives whether it is accepted.
        /// </summary>
        ReactiveCommand<RxVoid, bool> Connect { get; }

        /// <summary>
        /// Gets a value indicating whether <see cref="Connect" /> can run: an address is typed.
        /// </summary>
        bool CanConnect { get; }

        /// <summary>
        /// Gets the errors of the start page: an address that <see cref="Connect" /> refused, or a server that the gate of its
        /// page could not open, shown through <see cref="ShowUnreachable" />.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that refuse the typed address.
        /// </summary>
        IReadOnlyList<string> AddressErrors { get; }

        /// <summary>
        /// Gets the descriptions of the <see cref="Errors" /> that report a server the gate of its page could not open.
        /// </summary>
        IReadOnlyList<string> ServerErrors { get; }

        /// <summary>
        /// Gets a value indicating whether the circuit already holds a connection, so that the page leaves for the Home page at
        /// once; <see cref="Connect" /> does not change it.
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Gets the base path that names the connected or accepted server, <c>/{server segment}/</c>, or <see langword="null" /> when
        /// there is none.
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
