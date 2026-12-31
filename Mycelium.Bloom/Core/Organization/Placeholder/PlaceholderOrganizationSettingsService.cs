// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationSettingsService.cs" company="Starion Group S.A.">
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

    /// <summary>
    /// Answers with the settings of a mocked organization, until the Fabric client reads the real ones. A change is echoed, not
    /// kept: reading the settings again gives the mocked values.
    /// </summary>
    /// <remarks>
    /// Placeholder of the organization settings, to be replaced by the Fabric client when it is bound; only the service
    /// registration changes then.
    /// </remarks>
    public sealed class PlaceholderOrganizationSettingsService : IOrganizationSettingsService
    {
        /// <summary>
        /// The time during which an invitation of a mocked organization can be accepted, which the placeholder invitations
        /// share so that their expiry and the settings agree.
        /// </summary>
        public static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);

        /// <summary>
        /// Holds the deletion policy given to every mocked organization.
        /// </summary>
        private readonly IOptions<OrganizationOptions> options;

        /// <summary>
        /// Provides the mocked organizations.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderOrganizationSettingsService" /> class.
        /// </summary>
        /// <param name="options">The options that choose the mocked deletion policy.</param>
        /// <param name="mockedDataService">The mocked data.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public PlaceholderOrganizationSettingsService(IOptions<OrganizationOptions> options, IMockedDataService mockedDataService)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(mockedDataService);

            this.options = options;
            this.mockedDataService = mockedDataService;
        }

        /// <summary>
        /// Gets the settings of a mocked organization: its own project creation policy, the deletion policy of the options,
        /// branching on for new projects and invitations that last seven days.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The settings, or the error of an unknown organization.</returns>
        public async Task<ErrorOr<OrganizationSettings>> GetSettingsAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            cancellationToken.ThrowIfCancellationRequested();

            var organization = this.mockedDataService.FindOrganization(organizationId);

            if (organization.IsError)
            {
                return organization.Errors;
            }

            return new OrganizationSettings(organization.Value.Policy?.AllowProjectCreation ?? false, this.options.Value.PlaceholderDeletionPolicy, BranchingEnabled: true, InvitationLifetime);
        }

        /// <summary>
        /// Answers with the settings of a mocked organization as the change would leave them.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The values to change.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The changed settings, or the error of an unknown organization.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        public async Task<ErrorOr<OrganizationSettings>> UpdateSettingsAsync(Guid organizationId, UpdateOrganizationSettingsRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var settings = await this.GetSettingsAsync(organizationId, cancellationToken);

            if (settings.IsError)
            {
                return settings;
            }

            return settings.Value with
            {
                MembersCanCreateProjects = request.MembersCanCreateProjects ?? settings.Value.MembersCanCreateProjects,
                DeletionPolicy = request.DeletionPolicy ?? settings.Value.DeletionPolicy,
                BranchingEnabled = request.BranchingEnabled ?? settings.Value.BranchingEnabled
            };
        }
    }
}
