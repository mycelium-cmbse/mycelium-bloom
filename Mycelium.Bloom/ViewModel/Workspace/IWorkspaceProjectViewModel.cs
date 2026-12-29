// ------------------------------------------------------------------------------------------------
// <copyright file="IWorkspaceProjectViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Workspace
{
    using System.ComponentModel;

    using ErrorOr;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    using SysML2.NET.Core.POCO.Root.Elements;

    using SySML2.NET.REST;

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    /// <summary>
    /// Owns the circuit-scoped project state for the address supplied by the workspace layout and read by the header.
    /// </summary>
    public interface IWorkspaceProjectViewModel : INotifyPropertyChanged
    {
        /// <summary>
        /// Gets the errors of the last opening: a project the server does not know, or a server that cannot be reached.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the opened project, or <see langword="null" /> before it is read or after the workspace is left.
        /// </summary>
        Project Project { get; }

        /// <summary>Gets the canonical roots, empty for an empty branch or null while no model is available.</summary>
        IReadOnlyList<IElement> ModelRoots { get; }

        /// <summary>Checks that the session still targets the successfully opened workspace.</summary>
        /// <param name="context">The session context of the operation.</param>
        /// <returns>Whether the connection and active branch match the published project.</returns>
        bool IsCurrent(ISessionContext context);

        /// <summary>
        /// Gets the organization the project was opened from, or <see langword="null" /> when it was opened from the Home page or
        /// the organization cannot be read.
        /// </summary>
        Organization Organization { get; }

        /// <summary>
        /// Gets the address of the overview of <see cref="Organization" />, or <see langword="null" /> without one.
        /// </summary>
        string OrganizationPath { get; }

        /// <summary>
        /// Gets a value indicating whether the layout should show the not found page because the project is missing or inaccessible.
        /// </summary>
        bool IsNotFound { get; }

        /// <summary>
        /// Gets the page to leave for in place of the workspace: the start page when no connection is open, the error page when
        /// the server cannot be reached, or <see langword="null" /> to stay.
        /// </summary>
        string LeavePath { get; }

        /// <summary>
        /// Gets the command that opens a changed workspace address and ignores repeats, including while the request is pending.
        /// </summary>
        ReactiveCommand<WorkspaceProjectAddress, RxVoid> Open { get; }

        /// <summary>
        /// Cancels the pending request and forgets the project and its address so the same address can be opened again.
        /// </summary>
        void Close();
    }
}
