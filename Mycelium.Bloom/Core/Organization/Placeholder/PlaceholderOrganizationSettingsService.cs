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

    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Model;

    /// <summary>
    /// Answers with the defaults of a mocked organization, until the Fabric client reads the real ones.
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
        /// Provides the mocked organizations.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderOrganizationSettingsService" /> class.
        /// </summary>
        /// <param name="mockedDataService">The mocked data.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="mockedDataService" /> is <see langword="null" />.</exception>
        public PlaceholderOrganizationSettingsService(IMockedDataService mockedDataService)
        {
            ArgumentNullException.ThrowIfNull(mockedDataService);

            this.mockedDataService = mockedDataService;
        }

        /// <summary>
        /// Gets the defaults of a mocked organization: branching is on for new projects and an invitation lasts seven days.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The settings, or the error of an unknown organization.</returns>
        public async Task<ErrorOr<OrganizationSettings>> GetSettingsAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            cancellationToken.ThrowIfCancellationRequested();

            if (this.mockedDataService.FindOrganization(organizationId) is { IsError: true } missing)
            {
                return missing.Errors;
            }

            return new OrganizationSettings(BranchingEnabled: true, InvitationLifetime);
        }
    }
}
