// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationProjectService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization.Placeholder
{
    using ErrorOr;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Answers with the mocked projects until the Fabric client provides the real ones. It applies no visibility
    /// rule: every mocked project of the organization is returned. A created, archived or deleted project is only echoed,
    /// never stored, and no rule refuses it: the unique name, the rights and the deletion policy belong to the real service.
    /// </summary>
    /// <remarks>
    /// Placeholder of the projects page, to be replaced by the Fabric client when it is bound; only the service
    /// registration changes then. The visibility rule that <see cref="IOrganizationProjectService" /> promises (only the
    /// projects the current account may see) is a later logic issue.
    /// </remarks>
    public sealed class PlaceholderOrganizationProjectService : IOrganizationProjectService
    {
        /// <summary>
        /// The error returned for an identifier that no mocked organization has.
        /// </summary>
        private static readonly Error OrganizationNotFound = Error.NotFound(ErrorCodes.NotFound, "The organization does not exist.");

        /// <summary>
        /// The error returned for a project that no mocked organization has.
        /// </summary>
        private static readonly Error ProjectNotFound = Error.NotFound(ErrorCodes.NotFound, "The project does not exist.");

        /// <summary>
        /// The projects that use a mocked project, by the name of the used project. The SDK has no project usage yet, so the
        /// usages that the delete confirmation shows are kept here.
        /// </summary>
        private static readonly Dictionary<string, string[]> ProjectUsages = new()
        {
            ["Thermal Reference Models"] = ["Aurora Orbiter", "Ocean Survey"],
            ["Propulsion Research"] = ["Mars Sample Relay"]
        };

        /// <summary>
        /// Provides the mocked organizations, their projects and the current account.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Dates a created or archived project.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// The options, whose deletion policy the placeholder applies to every organization.
        /// </summary>
        private readonly OrganizationOptions options;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderOrganizationProjectService" /> class.
        /// </summary>
        /// <param name="mockedDataService">The provider of the mocked organizations and their projects.</param>
        /// <param name="timeProvider">The clock that dates a created or archived project.</param>
        /// <param name="options">The options that choose the deletion policy of the placeholder.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public PlaceholderOrganizationProjectService(IMockedDataService mockedDataService, TimeProvider timeProvider, IOptions<OrganizationOptions> options)
        {
            ArgumentNullException.ThrowIfNull(mockedDataService);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(options);

            this.mockedDataService = mockedDataService;
            this.timeProvider = timeProvider;
            this.options = options.Value;
        }

        /// <summary>
        /// Gets the mocked projects of an organization.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The projects, or an <see cref="ErrorCodes.NotFound" /> error when no mocked organization has the identifier.
        /// </returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<IReadOnlyList<FunctionalProject>>> GetProjectsAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var organization = this.mockedDataService.Organizations.Values.FirstOrDefault(candidate => candidate.Id == organizationId);

            if (organization == null)
            {
                return OrganizationNotFound;
            }

            IReadOnlyList<FunctionalProject> projects = [.. organization.Projects.OfType<FunctionalProject>()];

            return await ErrorOrFactory.FromAsync(projects);
        }

        /// <summary>
        /// Echoes the new project, private, in preparation, with the current account as its Project Administrator. Nothing is
        /// kept: the page adds the returned project to its list.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The values of the new project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The created project, or the error of an unknown organization.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        public async Task<ErrorOr<FunctionalProject>> CreateProjectAsync(Guid organizationId, NewProjectRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            var organization = this.mockedDataService.Organizations.Values.FirstOrDefault(candidate => candidate.Id == organizationId);

            if (organization == null)
            {
                return OrganizationNotFound;
            }

            var now = this.timeProvider.GetUtcNow().UtcDateTime;
            var project = new FunctionalProject
            {
                Id = Guid.NewGuid(),
                EngineeringProjectId = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                Visibility = ProjectVisibility.Private,
                CurrentMode = request.Mode,
                Lifecycle = ProjectLifecycleKind.Preparation,
                CreatedOn = now,
                UpdatedOn = now
            };

            project.Involves.Add(new ProjectMember { Id = Guid.NewGuid(), User = this.mockedDataService.CurrentUser, OwningProject = project, Role = ProjectMemberRole.Administrator });

            return await ErrorOrFactory.FromAsync(project);
        }

        /// <summary>
        /// Tells for each mocked project of an organization whether the current account may change its lifecycle and delete
        /// it, which a Project Administrator may.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The access to each project, or the error of an unknown organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<IReadOnlyList<ProjectAccess>>> GetProjectAccessAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var organization = this.mockedDataService.Organizations.Values.FirstOrDefault(candidate => candidate.Id == organizationId);

            if (organization == null)
            {
                return OrganizationNotFound;
            }

            IReadOnlyList<ProjectAccess> access = [.. organization.Projects.OfType<FunctionalProject>().Select(project => new ProjectAccess(project.Id, this.IsAdministeredByCurrentUser(project), this.MayDelete(project)))];

            return await ErrorOrFactory.FromAsync(access);
        }

        /// <summary>
        /// Echoes a mocked project in a new lifecycle state, updated now. The mocked project itself is not changed.
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="target">The new lifecycle state.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The project in its new state, or the error of an unknown project.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<FunctionalProject>> ChangeLifecycleAsync(Guid projectId, ProjectLifecycleKind target, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindProject(projectId) is not { } project)
            {
                return ProjectNotFound;
            }

            var changed = new FunctionalProject
            {
                Id = project.Id,
                EngineeringProjectId = project.EngineeringProjectId,
                Name = project.Name,
                Description = project.Description,
                Visibility = project.Visibility,
                CurrentMode = project.CurrentMode,
                Lifecycle = target,
                CreatedOn = project.CreatedOn,
                UpdatedOn = this.timeProvider.GetUtcNow().UtcDateTime
            };

            changed.Involves.AddRange(project.Involves);

            return await ErrorOrFactory.FromAsync(changed);
        }

        /// <summary>
        /// Tells what deleting a mocked project removes and which projects use it, under the deletion policy of the placeholder.
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The impact of the deletion, or the error of an unknown project.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<ProjectDeletionImpact>> GetProjectDeletionImpactAsync(Guid projectId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindProject(projectId) is not { } project)
            {
                return ProjectNotFound;
            }

            return await ErrorOrFactory.FromAsync(new ProjectDeletionImpact(project.BranchRules.Count, 0, project.Involves.Count, FindUsages(project), this.options.PlaceholderDeletionPolicy));
        }

        /// <summary>
        /// Echoes the identifier of a mocked project as deleted.
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the deleted project, or the error of an unknown project.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<Guid>> DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindProject(projectId) is not { } project)
            {
                return ProjectNotFound;
            }

            return await ErrorOrFactory.FromAsync(project.Id);
        }

        /// <summary>
        /// Gets the names of the projects that use a mocked project.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns>The names, or none when no project uses it.</returns>
        private static IReadOnlyList<string> FindUsages(FunctionalProject project)
        {
            return ProjectUsages.GetValueOrDefault(project.Name, []);
        }

        /// <summary>
        /// Finds a mocked project in every mocked organization.
        /// </summary>
        /// <param name="projectId">The identifier of the project.</param>
        /// <returns>The project, or <see langword="null" /> when no mocked organization has it.</returns>
        private FunctionalProject FindProject(Guid projectId)
        {
            return this.mockedDataService.Organizations.Values.SelectMany(organization => organization.Projects).OfType<FunctionalProject>().FirstOrDefault(project => project.Id == projectId);
        }

        /// <summary>
        /// Tells whether the current account is a Project Administrator of a project.
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns><see langword="true" /> when the current account administers the project.</returns>
        private bool IsAdministeredByCurrentUser(FunctionalProject project)
        {
            return project.Involves.Any(member => member.User == this.mockedDataService.CurrentUser && member.Role == ProjectMemberRole.Administrator);
        }

        /// <summary>
        /// Tells whether the current account may delete a project: an Organization Administrator deletes any project of the
        /// organization, another member only the projects they administer (SSS-OA-PROJ-PFY).
        /// </summary>
        /// <param name="project">The project.</param>
        /// <returns><see langword="true" /> when the current account may delete the project.</returns>
        private bool MayDelete(FunctionalProject project)
        {
            return this.options.PlaceholderRole is OrganizationMembershipRole.Administrator or OrganizationMembershipRole.Owner || this.IsAdministeredByCurrentUser(project);
        }
    }
}
