// ------------------------------------------------------------------------------------------------
// <copyright file="AccountOrganizationsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using DynamicData;

    using ErrorOr;

    using Mycelium.Bloom.Core.Organization;

    /// <summary>
    /// Loads the organizations of the current account once, when it is created, sorted by name, letter by letter.
    /// </summary>
    public sealed class AccountOrganizationsViewModel : ListLoadingViewModel<OrganizationCardViewModel>, IAccountOrganizationsViewModel
    {
        /// <summary>
        /// Provides the organizations of the account.
        /// </summary>
        private readonly IAccountOrganizationService organizationService;

        /// <summary>
        /// Initializes a new instance of the <see cref="AccountOrganizationsViewModel" /> class and starts loading the organizations.
        /// </summary>
        /// <param name="organizationService">The service that provides the organizations.</param>
        /// <param name="logger">The logger that receives a failure to load them.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="organizationService" /> or <paramref name="logger" /> is <see langword="null" />.</exception>
        public AccountOrganizationsViewModel(IAccountOrganizationService organizationService, ILogger<AccountOrganizationsViewModel> logger)
            : base("organizations", logger)
        {
            ArgumentNullException.ThrowIfNull(organizationService);

            this.organizationService = organizationService;
            this.BeginLoad();
        }

        /// <summary>
        /// Gets the cards, which a creation ViewModel adds the card of a new organization to without a new request.
        /// </summary>
        public ISourceList<OrganizationCardViewModel> Organizations => this.Source;

        /// <summary>
        /// Gets the organizations of the account as cards, sorted by name, letter by letter.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The cards, or the errors of the service.</returns>
        protected override async Task<ErrorOr<IReadOnlyList<OrganizationCardViewModel>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            var result = await this.organizationService.GetAccountOrganizationsAsync(cancellationToken);

            return result.Then(organizations => (IReadOnlyList<OrganizationCardViewModel>)
                [.. organizations.OrderBy(organization => organization.Organization.Name, StringComparer.Ordinal).Select(organization => new OrganizationCardViewModel(organization))]);
        }
    }
}
