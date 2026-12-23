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

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    /// <summary>
    /// Defines the project opened in the workspace: read once from the address of the workspace by the page that shows it, and read
    /// by every part of the workspace that names it, such as the breadcrumb of the header.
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
        /// Gets a value indicating whether the address names a project that does not exist or that the account may not open, so
        /// that the page shows the not found page.
        /// </summary>
        bool IsNotFound { get; }

        /// <summary>
        /// Gets the page to leave for in place of the workspace: the start page when no connection is open, the error page when
        /// the server cannot be reached, or <see langword="null" /> to stay.
        /// </summary>
        string LeavePath { get; }

        /// <summary>
        /// Gets the command that opens the project named by the workspace address.
        /// </summary>
        ReactiveCommand<WorkspaceProjectAddress, RxVoid> Open { get; }

        /// <summary>
        /// Forgets the opened project, when the page that opened it is removed.
        /// </summary>
        void Close();
    }
}
