// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDefaultsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Edits the defaults that an organization gives to its new projects. The chosen values stay when a save fails, so that it
    /// can be tried again, until the user cancels them.
    /// </summary>
    public sealed class ProjectDefaultsViewModel : SettingsSectionViewModelBase, IProjectDefaultsViewModel
    {
        /// <summary>
        /// Holds whether the save can run.
        /// </summary>
        private readonly ObservableAsPropertyHelper<bool> canSave;

        /// <summary>
        /// Holds whether the cancel can run.
        /// </summary>
        private readonly ObservableAsPropertyHelper<bool> canCancel;

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectDefaultsViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the page, which holds the organization.</param>
        /// <param name="settings">The settings read by the page.</param>
        /// <param name="settingsService">The service that saves the settings.</param>
        /// <param name="logger">Receives the failure of a save.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ProjectDefaultsViewModel(IOrganizationContextViewModel context, OrganizationSettings settings, IOrganizationSettingsService settingsService, ILogger<ProjectDefaultsViewModel> logger)
            : base(context, settings, settingsService, logger)
        {
            this.ShowSaved();

            this.canSave = this.WhenAnyValue(viewModel => viewModel.DeletionPolicy, viewModel => viewModel.BranchingEnabled, viewModel => viewModel.Saved, viewModel => viewModel.IsBusy, (policy, branching, saved, busy) => !busy && (policy != saved.DeletionPolicy || branching != saved.BranchingEnabled))
                .ToProperty(this, viewModel => viewModel.CanSave, scheduler: ImmediateSequencer.Instance);
            this.SaveCommand = ReactiveCommand.CreateFromTask(this.SaveChangesAsync, this.WhenAnyValue(viewModel => viewModel.CanSave));
            this.CancelCommand = ReactiveCommand.Create(this.Cancel, this.WhenAnyValue(viewModel => viewModel.IsBusy, busy => !busy));
            this.canCancel = this.CancelCommand.CanExecute.ToProperty(this, viewModel => viewModel.CanCancel, scheduler: ImmediateSequencer.Instance);
            this.Disposables.AddRange([this.canSave, this.canCancel, this.SaveCommand, this.CancelCommand, this.SaveCommand.ThrownExceptions.Merge(this.CancelCommand.ThrownExceptions).Subscribe(this.LogCommandFailure)]);
        }

        /// <summary>
        /// Gets or sets the chosen project deletion policy (SSS-OA-PROJ-PFY).
        /// </summary>
        public ProjectDeletionPolicy DeletionPolicy
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether branching is on by default for a new project (SSS-OA-VC-BE2).
        /// </summary>
        public bool BranchingEnabled
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether a value differs from the saved one and no save is running.
        /// </summary>
        public bool CanSave => this.canSave.Value;

        /// <summary>
        /// Gets a value indicating whether the changes can be cancelled, which waits for a running save.
        /// </summary>
        public bool CanCancel => this.canCancel.Value;

        /// <summary>
        /// Gets the command that saves the changed values.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }

        /// <summary>
        /// Gets the command that shows the saved values again.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> CancelCommand { get; }

        /// <summary>
        /// Shows the saved values.
        /// </summary>
        private void ShowSaved()
        {
            this.DeletionPolicy = this.Saved.DeletionPolicy;
            this.BranchingEnabled = this.Saved.BranchingEnabled;
        }

        /// <summary>
        /// Shows the saved values again and forgets the errors, unless a save is running.
        /// </summary>
        private void Cancel()
        {
            if (this.IsBusy)
            {
                return;
            }

            this.ClearErrors();
            this.ShowSaved();
        }

        /// <summary>
        /// Saves the values of the card, unless none of them changed or a save is running, and shows them as the service saved
        /// them.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the save.</param>
        /// <returns>A task that completes when the save ended.</returns>
        private async Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (this.CanSave && await this.SaveAsync(new UpdateOrganizationSettingsRequest { DeletionPolicy = this.DeletionPolicy, BranchingEnabled = this.BranchingEnabled }, cancellationToken))
            {
                this.ShowSaved();
            }
        }
    }
}
