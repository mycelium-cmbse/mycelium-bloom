// ------------------------------------------------------------------------------------------------
// <copyright file="IServerSessionGateViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Session
{
    using System.ComponentModel;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Defines the gate that opens the server named by the address of a page before the page is shown, so that a refreshed or
    /// shared page works on the same server.
    /// </summary>
    public interface IServerSessionGateViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets or sets the first segment of the base address, which names the server when the address works on one.
        /// </summary>
        string BaseSegment { get; set; }

        /// <summary>
        /// Gets a value indicating whether the pages can be shown: the address names no server, or the session holds a
        /// connection to the server it names.
        /// </summary>
        bool ShowsPages { get; }

        /// <summary>
        /// Gets the host, and port when it is not the default one, of the server that the address names, or
        /// <see langword="null" /> when it names none.
        /// </summary>
        string ServerName { get; }

        /// <summary>
        /// Gets the command that opens the connection to the server of the address, and gives whether the pages can be shown.
        /// It is the only place where the start page and a shared link open a connection.
        /// </summary>
        ReactiveCommand<RxVoid, bool> Open { get; }
    }
}
