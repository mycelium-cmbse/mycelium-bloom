// ------------------------------------------------------------------------------------------------
// <copyright file="HomeProjectRowViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Home
{
    using System.Globalization;

    using Mycelium.Bloom.Core.Session;

    using Project = SysML2.NET.PSM.DTO.Project;

    /// <summary>
    /// Holds one row of the projects of the Home page: the name and description of a project of the server, how long ago it
    /// was created, in the same words and culture as the other project lists, and the workspace that opens it.
    /// </summary>
    public sealed class HomeProjectRowViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="HomeProjectRowViewModel" /> class.
        /// </summary>
        /// <param name="project">The project of the server to show.</param>
        /// <param name="now">The current time, from which the creation is told.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="project" /> is <see langword="null" />.</exception>
        public HomeProjectRowViewModel(Project project, DateTimeOffset now)
        {
            ArgumentNullException.ThrowIfNull(project);

            this.Name = project.Name;
            this.Description = project.Description;
            this.CreatedText = new DateTimeOffset(DateTime.SpecifyKind(project.Created, DateTimeKind.Utc)).Humanize(now, CultureInfo.InvariantCulture);
            this.WorkspacePath = WorkspaceRoutes.GetProjectPath(project.Id);
        }

        /// <summary>
        /// Gets the address of the modelling workspace that opens the project.
        /// </summary>
        public string WorkspacePath { get; }

        /// <summary>
        /// Gets the name of the project.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the description of the project.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Gets how long ago the project was created, in words.
        /// </summary>
        public string CreatedText { get; }
    }
}
