// ------------------------------------------------------------------------------------------------
// <copyright file="ArchiveProjectDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using ErrorOr;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    /// <summary>
    /// Archives a project: it moves the project to the Archived lifecycle state and publishes the project in its new state.
    /// </summary>
    public sealed class ArchiveProjectDialogViewModel : FormDialogViewModelBase<ProjectRowViewModel, FunctionalProject>, IArchiveProjectDialogViewModel
    {
        /// <summary>
        /// Moves the project to its new state.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// Initializes a new instance of the <see cref="ArchiveProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="projectService">The service that moves the project to its new state.</param>
        /// <param name="logger">The logger that receives the failures and the refusals of the archiving.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ArchiveProjectDialogViewModel(IOrganizationProjectService projectService, ILogger<ArchiveProjectDialogViewModel> logger)
            : base(logger, "project archiving")
        {
            ArgumentNullException.ThrowIfNull(projectService);

            this.projectService = projectService;
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject).Select(project => project is { CanArchive: true }));
        }

        /// <summary>
        /// Moves the project of the row to the Archived lifecycle state.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The project in its new state, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<FunctionalProject>> SendAsync(CancellationToken cancellationToken)
        {
            return this.projectService.ChangeLifecycleAsync(this.Subject.Id, ProjectLifecycleKind.Archived, cancellationToken);
        }
    }
}
