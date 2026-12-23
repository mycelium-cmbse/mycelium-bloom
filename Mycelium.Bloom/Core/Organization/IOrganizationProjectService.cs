// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationProjectService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Provides the projects of an organization that the current account may see, and creates, archives and deletes them.
    /// Counting, searching and filtering the projects is done by whoever shows them. The calls on one project take its
    /// identifier only: the server checks that the account may see and change it, and names only the projects it may see.
    /// </summary>
    public interface IOrganizationProjectService
    {
        /// <summary>
        /// Gets the projects of an organization. The list is neither paged nor filtered: the view pages and narrows what it
        /// shows.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The projects, or an error: <see cref="ErrorCodes.NotFound" /> when the organization does not
        /// exist and <see cref="ErrorCodes.Unavailable" /> when the projects cannot be retrieved.
        /// </returns>
        Task<ErrorOr<IReadOnlyList<FunctionalProject>>> GetProjectsAsync(Guid organizationId, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a project in an organization, with the current account as its Project Administrator (SSS-CC-SS-FUU).
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The values of the new project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The created project, or an error: <see cref="ErrorCodes.NotFound" /> when the organization does not exist,
        /// <see cref="ErrorCodes.Conflict" /> for a name already taken, whose field is named in the metadata, and
        /// <see cref="ErrorCodes.Unavailable" /> when the project cannot be created.
        /// </returns>
        Task<ErrorOr<FunctionalProject>> CreateProjectAsync(Guid organizationId, NewProjectRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Gets what the current account may do with each project of an organization.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The access to each project, or an error: <see cref="ErrorCodes.NotFound" /> when the organization does not exist and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<IReadOnlyList<ProjectAccess>>> GetProjectAccessAsync(Guid organizationId, CancellationToken cancellationToken);

        /// <summary>
        /// Moves a project to another lifecycle state (SSS-PA-STATE-M8T).
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="target">The lifecycle state to move the project to.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The project in its new state, or an error: <see cref="ErrorCodes.NotFound" /> when the project does not exist,
        /// <see cref="ErrorCodes.Forbidden" /> when the account may not change its state, and <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<FunctionalProject>> ChangeLifecycleAsync(Guid projectId, ProjectLifecycleKind target, CancellationToken cancellationToken);

        /// <summary>
        /// Gets what the deletion of a project would remove, the projects that use it and the deletion policy of its
        /// organization, in one request.
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The impact, or an error: <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<ProjectDeletionImpact>> GetProjectDeletionImpactAsync(Guid projectId, CancellationToken cancellationToken);

        /// <summary>
        /// Deletes a project under the deletion policy of its organization (SSS-OA-PROJ-PFY).
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The identifier of the deleted project, or an error: <see cref="ErrorCodes.Conflict" /> when the policy forbids to delete
        /// a project that other projects use, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<Guid>> DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken);
    }
}
