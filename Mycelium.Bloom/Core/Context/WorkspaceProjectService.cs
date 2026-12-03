// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Context
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.WebUtilities;

    /// <summary>
    /// Reads the open project from the workspace address, the one place of Bloom that does so.
    /// </summary>
    public sealed class WorkspaceProjectService : IWorkspaceProjectService
    {
        /// <summary>
        /// The query parameter of the workspace address that holds the identifier of the open project.
        /// </summary>
        public const string ProjectParameterName = "project";

        /// <summary>
        /// Blazor's authoritative navigation service, which holds the current address.
        /// </summary>
        private readonly NavigationManager navigationManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkspaceProjectService" /> class.
        /// </summary>
        /// <param name="navigationManager">Blazor's authoritative navigation service.</param>
        public WorkspaceProjectService(NavigationManager navigationManager)
        {
            ArgumentNullException.ThrowIfNull(navigationManager);

            this.navigationManager = navigationManager;
        }

        /// <summary>
        /// Gets the identifier of the project named by the current address, or <see langword="null" /> when the address names none.
        /// </summary>
        public string ProjectId
        {
            get
            {
                var query = QueryHelpers.ParseQuery(this.navigationManager.ToAbsoluteUri(this.navigationManager.Uri).Query);

                return query.TryGetValue(ProjectParameterName, out var project) && !string.IsNullOrWhiteSpace(project) ? project.ToString() : null;
            }
        }
    }
}
