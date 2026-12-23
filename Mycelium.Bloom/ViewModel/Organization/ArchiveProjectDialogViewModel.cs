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

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Archives a project: it moves the project to the Archived lifecycle state and tells who listens which project it is, in
    /// its new state.
    /// </summary>
    public sealed partial class ArchiveProjectDialogViewModel : FormDialogViewModelBase<FunctionalProject>, IArchiveProjectDialogViewModel
    {
        /// <summary>
        /// Moves the project to its new state.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// Receives the failure and the refusals of the archiving.
        /// </summary>
        private readonly ILogger<ArchiveProjectDialogViewModel> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ArchiveProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="projectService">The service that moves the project to another lifecycle state.</param>
        /// <param name="logger">The logger that receives a failure of the archiving.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ArchiveProjectDialogViewModel(IOrganizationProjectService projectService, ILogger<ArchiveProjectDialogViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(projectService);
            ArgumentNullException.ThrowIfNull(logger);

            this.projectService = projectService;
            this.logger = logger;
            this.OpenCommand = ReactiveCommand.Create<ProjectRowViewModel>(this.Open);
            this.ConfirmCommand = ReactiveCommand.CreateFromTask(this.ConfirmAsync);
            this.Disposables.AddRange([this.OpenCommand, this.ConfirmCommand, Observable.Merge(this.OpenCommand.ThrownExceptions, this.ConfirmCommand.ThrownExceptions).Subscribe(this.LogArchiveFailure)]);
        }

        /// <inheritdoc />
        public ProjectRowViewModel Project { get; private set; }

        /// <inheritdoc />
        public IObservable<FunctionalProject> Archived => this.Results;

        /// <inheritdoc />
        public ReactiveCommand<ProjectRowViewModel, RxVoid> OpenCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> ConfirmCommand { get; }

        /// <inheritdoc />
        protected override bool CanSubmit => this.Project is not null;

        /// <inheritdoc />
        protected override void HandleRefusal(Error error)
        {
            this.LogArchiveError(error.Code);
        }

        /// <summary>
        /// Logs the failure to archive a project.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The project could not be archived.")]
        private partial void LogArchiveFailure(Exception exception);

        /// <summary>
        /// Logs the error code of a refused archiving.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The project archiving was refused: {Code}.")]
        private partial void LogArchiveError(string code);

        /// <summary>
        /// Remembers the project to archive, clears the previous refusal and opens the dialog.
        /// </summary>
        /// <param name="project">The row of the project.</param>
        private void Open(ProjectRowViewModel project)
        {
            ArgumentNullException.ThrowIfNull(project);

            this.Project = project;
            this.Errors = [];
            this.IsOpen = true;
        }

        /// <summary>
        /// Moves the project to the Archived state.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the project is archived or refused.</returns>
        private Task ConfirmAsync(CancellationToken cancellationToken)
        {
            return this.SubmitAsync(token => this.projectService.ChangeLifecycleAsync(this.Project.Id, ProjectLifecycleKind.Archived, token), this.LogArchiveFailure, cancellationToken);
        }
    }
}
