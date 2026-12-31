// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationPoliciesViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Switches the policies of an organization. A switch moves at once, is saved, and goes back when the save fails.
    /// </summary>
    public sealed class OrganizationPoliciesViewModel : SettingsSectionViewModelBase, IOrganizationPoliciesViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="OrganizationPoliciesViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the page, which holds the organization.</param>
        /// <param name="settings">The settings read by the page.</param>
        /// <param name="settingsService">The service that saves the settings.</param>
        /// <param name="logger">Receives the failure of a save.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public OrganizationPoliciesViewModel(IOrganizationContextViewModel context, OrganizationSettings settings, IOrganizationSettingsService settingsService, ILogger<OrganizationPoliciesViewModel> logger)
            : base(context, settings, settingsService, logger)
        {
            this.MembersCanCreateProjects = settings.MembersCanCreateProjects;
            this.ChangeMembersCanCreateProjectsCommand = ReactiveCommand.CreateFromTask<bool>(this.ChangeMembersCanCreateProjectsAsync);
            this.Disposables.AddRange([this.ChangeMembersCanCreateProjectsCommand, this.ChangeMembersCanCreateProjectsCommand.ThrownExceptions.Subscribe(this.LogCommandFailure)]);
        }

        /// <summary>
        /// Gets a value indicating whether an organization member may create projects (SSS-OA-ROLE-PQH).
        /// </summary>
        public bool MembersCanCreateProjects
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that saves whether an organization member may create projects.
        /// </summary>
        public ReactiveCommand<bool, RxVoid> ChangeMembersCanCreateProjectsCommand { get; }

        /// <summary>
        /// Shows the new value, saves it, and shows the value that is saved in the end. A second change during a save is
        /// ignored and notified, so that the switch goes back to the value being saved.
        /// </summary>
        /// <param name="enabled">Whether an organization member may create projects.</param>
        /// <param name="cancellationToken">The token that cancels the save.</param>
        /// <returns>A task that completes when the save ended.</returns>
        private async Task ChangeMembersCanCreateProjectsAsync(bool enabled, CancellationToken cancellationToken)
        {
            if (this.IsBusy)
            {
                this.RaisePropertyChanged(nameof(this.MembersCanCreateProjects));
                return;
            }

            this.MembersCanCreateProjects = enabled;
            await this.SaveAsync(new UpdateOrganizationSettingsRequest { MembersCanCreateProjects = enabled }, cancellationToken);
            this.MembersCanCreateProjects = this.Saved.MembersCanCreateProjects;
        }
    }
}
