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
    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    /// <summary>
    /// Loads the organizations of the current account once, when it is created, and adds the one that its dialog creates. The view
    /// sorts them, as it searches and pages a list.
    /// </summary>
    public sealed class AccountOrganizationsViewModel : ListLoadingViewModel<OrganizationCardViewModel, Guid>, IAccountOrganizationsViewModel
    {
        /// <summary>
        /// Provides the organizations of the account.
        /// </summary>
        private readonly IAccountOrganizationService organizationService;

        /// <summary>
        /// Holds whether an organization can be created now.
        /// </summary>
        private readonly ObservableAsPropertyHelper<bool> canCreateOrganization;

        /// <summary>
        /// Initializes a new instance of the <see cref="AccountOrganizationsViewModel" /> class and starts loading the organizations.
        /// </summary>
        /// <param name="organizationService">The service that provides the organizations.</param>
        /// <param name="createCreateOrganization">Creates the dialog that creates an organization.</param>
        /// <param name="logger">The logger that receives a failure to load them.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public AccountOrganizationsViewModel(IAccountOrganizationService organizationService, Func<ICreateOrganizationDialogViewModel> createCreateOrganization, ILogger<AccountOrganizationsViewModel> logger)
            : base("organizations", logger, card => card.Id)
        {
            ArgumentNullException.ThrowIfNull(organizationService);

            this.organizationService = organizationService;
            this.CreateOrganization = this.AttachDialog<ICreateOrganizationDialogViewModel, AccountOrganization>(createCreateOrganization, created => this.InsertLoadedRow(new OrganizationCardViewModel(created)));
            this.canCreateOrganization = this.WhenAnyValue(viewModel => viewModel.IsBusy, viewModel => viewModel.Errors, (busy, errors) => !busy && errors.Count == 0).ToProperty(this, viewModel => viewModel.CanCreateOrganization, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.canCreateOrganization);
            this.BeginLoad();
        }

        /// <summary>
        /// Gets the cards, which receive the card of a created organization without a new request.
        /// </summary>
        public ISourceList<OrganizationCardViewModel> Organizations => this.Source;

        /// <summary>
        /// Gets the dialog that creates an organization, which any account can do.
        /// </summary>
        public ICreateOrganizationDialogViewModel CreateOrganization { get; }

        /// <summary>
        /// Gets a value indicating whether an organization can be created now, which waits for the list that receives its card.
        /// </summary>
        public bool CanCreateOrganization => this.canCreateOrganization.Value;

        /// <summary>
        /// Gets the organizations of the account as cards.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The cards, or the errors of the service.</returns>
        protected override async Task<ErrorOr<IReadOnlyList<OrganizationCardViewModel>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            var result = await this.organizationService.GetAccountOrganizationsAsync(cancellationToken);

            return result.Then(organizations => (IReadOnlyList<OrganizationCardViewModel>)[.. organizations.Select(organization => new OrganizationCardViewModel(organization))]);
        }
    }
}
