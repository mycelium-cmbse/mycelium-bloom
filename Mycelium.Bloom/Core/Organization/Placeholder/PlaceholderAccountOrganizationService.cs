// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderAccountOrganizationService.cs" company="Starion Group S.A.">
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
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Answers with the mocked organizations that the mocked current user belongs to, until the Fabric client provides the real
    /// ones. The configuration can give the account no organization, to see the first-run state.
    /// </summary>
    /// <remarks>
    /// Placeholder of the account organizations, to be replaced by the Fabric client when it is bound; only the service
    /// registration changes then.
    /// </remarks>
    public sealed class PlaceholderAccountOrganizationService : IAccountOrganizationService
    {
        /// <summary>
        /// Provides the organization options, among them the switch that gives the account no organization.
        /// </summary>
        private readonly IOptions<OrganizationOptions> options;

        /// <summary>
        /// Provides the mocked organizations and the mocked current user.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderAccountOrganizationService" /> class.
        /// </summary>
        /// <param name="options">The organization options.</param>
        /// <param name="mockedDataService">The mocked data.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="options" /> or <paramref name="mockedDataService" /> is <see langword="null" />.</exception>
        public PlaceholderAccountOrganizationService(IOptions<OrganizationOptions> options, IMockedDataService mockedDataService)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(mockedDataService);

            this.options = options;
            this.mockedDataService = mockedDataService;
        }

        /// <summary>
        /// Gets the mocked organizations of the current account, each with the role of its membership.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The organizations, which are none when the placeholder is set to the first-run state.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<IReadOnlyList<AccountOrganization>>> GetAccountOrganizationsAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var accountId = this.mockedDataService.CurrentUser.Id;

            IReadOnlyList<AccountOrganization> organizations = this.options.Value.PlaceholderFirstRun ? [] :
            [
                .. this.mockedDataService.Organizations
                    .Select(entry => (Entry: entry, Membership: entry.Value.InvolvedUser.FirstOrDefault(member => member.User.Id == accountId)))
                    .Where(candidate => candidate.Membership is not null)
                    .Select(candidate => new AccountOrganization(candidate.Entry.Value, candidate.Entry.Key, candidate.Membership.Role))
            ];

            return await ErrorOrFactory.FromAsync(organizations);
        }

        /// <summary>
        /// Answers with the organization of the request, administered by the current account, without keeping it; the slug of a
        /// mocked organization is refused.
        /// </summary>
        /// <param name="request">The organization to create.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The organization, or <see cref="OrganizationErrors.SlugTaken" />.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<AccountOrganization>> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            if (this.mockedDataService.Organizations.Keys.Contains(request.Slug, StringComparer.OrdinalIgnoreCase))
            {
                return OrganizationErrors.SlugTaken;
            }

            var organization = new Organization { Id = Guid.NewGuid(), Name = request.Name, Description = request.Description };
            var membership = new OrganizationMember { Id = Guid.NewGuid(), OwningOrganization = organization, Role = OrganizationMembershipRole.Administrator, User = this.mockedDataService.CurrentUser };
            organization.InvolvedUser.Add(membership);

            return await ErrorOrFactory.FromAsync(new AccountOrganization(organization, request.Slug, membership.Role));
        }
    }
}
