// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectRowViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Globalization;

    using Humanizer;

    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Holds one row of the projects list: the project as the SDK describes it, its number of members, how long ago it was
    /// updated and what the current account may do with it. The words and icons of its lifecycle, visibility and mode are the
    /// view's.
    /// </summary>
    public sealed class ProjectRowViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectRowViewModel" /> class.
        /// </summary>
        /// <param name="project">The project to show.</param>
        /// <param name="access">What the current account may do with the project.</param>
        /// <param name="now">The current time, from which the last update is told.</param>
        /// <param name="organizationSlug">The slug of the organization of the list, which the workspace keeps in its address.</param>
        /// <param name="buildActions">Builds the entries of the menu of the row from the row, or <see langword="null" /> for no menu entry.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="project" /> or <paramref name="access" /> is <see langword="null" />.</exception>
        public ProjectRowViewModel(FunctionalProject project, ProjectAccess access, DateTimeOffset now, string organizationSlug, Func<ProjectRowViewModel, IReadOnlyList<RowAction<ProjectRowViewModel>>> buildActions = null)
        {
            ArgumentNullException.ThrowIfNull(project);
            ArgumentNullException.ThrowIfNull(access);

            this.WorkspacePath = WorkspaceRoutes.GetProjectPath(project.EngineeringProjectId, organizationSlug);
            this.Id = project.Id;
            this.Access = access;
            this.Name = project.Name;
            this.Description = project.Description;
            this.Visibility = project.Visibility;
            this.Mode = project.CurrentMode;
            this.MemberCount = project.Involves.Count;
            this.Lifecycle = project.Lifecycle;
            this.UpdatedText = new DateTimeOffset(DateTime.SpecifyKind(project.UpdatedOn, DateTimeKind.Utc)).Humanize(now, CultureInfo.InvariantCulture);
            this.Actions = buildActions?.Invoke(this) ?? [];
        }

        /// <summary>
        /// Gets the address of the modelling workspace that opens the project, from the organization of the list.
        /// </summary>
        public string WorkspacePath { get; }

        /// <summary>
        /// Gets the identifier of the project.
        /// </summary>
        public Guid Id { get; }

        /// <summary>
        /// Gets what the current account may do with the project.
        /// </summary>
        public ProjectAccess Access { get; }

        /// <summary>
        /// Gets a value indicating whether the menu of the row offers Archive: the account may change the lifecycle state and the
        /// project is not archived yet.
        /// </summary>
        public bool CanArchive => this.Access.CanChangeLifecycle && this.Lifecycle != ProjectLifecycleKind.Archived;

        /// <summary>
        /// Gets a value indicating whether the menu of the row offers Delete.
        /// </summary>
        public bool CanDelete => this.Access.CanDelete;

        /// <summary>
        /// Gets the name of the project.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the short description of the project.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Gets who can see the project.
        /// </summary>
        public ProjectVisibility Visibility { get; }

        /// <summary>
        /// Gets how the members work on the project.
        /// </summary>
        public ProjectMode Mode { get; }

        /// <summary>
        /// Gets the number of members of the project.
        /// </summary>
        public int MemberCount { get; }

        /// <summary>
        /// Gets the lifecycle state of the project.
        /// </summary>
        public ProjectLifecycleKind Lifecycle { get; }

        /// <summary>
        /// Gets how long ago the project was updated, in words.
        /// </summary>
        public string UpdatedText { get; }

        /// <summary>
        /// Gets the entries of the menu of the row, only those the account may choose, built by the list that owns the commands.
        /// </summary>
        public IReadOnlyList<RowAction<ProjectRowViewModel>> Actions { get; }
    }
}
