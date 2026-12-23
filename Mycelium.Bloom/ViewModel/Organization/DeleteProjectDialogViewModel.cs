// ------------------------------------------------------------------------------------------------
// <copyright file="DeleteProjectDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Deletes a project: it loads what the deletion removes and the projects that use it, then deletes the project under the
    /// deletion policy of the organization and tells who listens which project is gone.
    /// </summary>
    public sealed partial class DeleteProjectDialogViewModel : FormDialogViewModelBase<Guid>, IDeleteProjectDialogViewModel
    {
        /// <summary>
        /// The error reported when what the deletion removes cannot be loaded. The cause is logged, not shown.
        /// </summary>
        private static readonly Error ImpactFailed = Error.Unexpected(ErrorCodes.Unavailable, "What the deletion removes could not be loaded.");

        /// <summary>
        /// Gets what the deletion removes and deletes the project.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// Receives the failures and the refusals.
        /// </summary>
        private readonly ILogger<DeleteProjectDialogViewModel> logger;

        /// <summary>
        /// The cancellation of the load of the impact that is running, or <see langword="null" /> when none runs.
        /// </summary>
        private CancellationTokenSource loading;

        /// <summary>
        /// Initializes a new instance of the <see cref="DeleteProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="projectService">The service that gives the impact of the deletion and deletes the project.</param>
        /// <param name="logger">The logger that receives a failure.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public DeleteProjectDialogViewModel(IOrganizationProjectService projectService, ILogger<DeleteProjectDialogViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(projectService);
            ArgumentNullException.ThrowIfNull(logger);

            this.projectService = projectService;
            this.logger = logger;
            this.OpenCommand = ReactiveCommand.CreateFromTask<ProjectRowViewModel>(this.OpenAsync);
            this.ConfirmCommand = ReactiveCommand.CreateFromTask(this.ConfirmAsync);
            this.Disposables.AddRange([this.OpenCommand, this.ConfirmCommand, Disposable.Create(this.CancelLoad)]);
            this.Disposables.Add(Observable.Merge(this.OpenCommand.ThrownExceptions, this.ConfirmCommand.ThrownExceptions).Subscribe(this.LogDeleteFailure));
            this.Disposables.Add(this.WhenAnyValue(model => model.IsOpen).Where(isOpen => !isOpen).Subscribe(_ => this.CancelLoad()));
            this.Disposables.Add(this.WhenAnyValue(model => model.Impact, model => model.IsLoadingImpact, model => model.ImpactLoadFailed, model => model.IsBusy).Subscribe(_ => this.CanConfirm = this.ComputeCanConfirm()));
        }

        /// <inheritdoc />
        public ProjectRowViewModel Project { get; private set; }

        /// <inheritdoc />
        public ProjectDeletionImpact Impact
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool IsLoadingImpact
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool ImpactLoadFailed
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool CanConfirm
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public IObservable<Guid> Deleted => this.Results;

        /// <inheritdoc />
        public ReactiveCommand<ProjectRowViewModel, RxVoid> OpenCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> ConfirmCommand { get; }

        /// <inheritdoc />
        protected override bool CanSubmit => this.Project is not null && this.Impact is not null && !this.Impact.IsBlocked;

        /// <inheritdoc />
        protected override void HandleRefusal(Error error)
        {
            this.LogDeleteError(error.Code);
        }

        /// <summary>
        /// Logs the failure to prepare or run the deletion of a project.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The deletion of a project could not be prepared or run.")]
        private partial void LogDeleteFailure(Exception exception);

        /// <summary>
        /// Logs the error code of a refused deletion or of a refused load of its impact.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The project deletion was refused: {Code}.")]
        private partial void LogDeleteError(string code);

        /// <summary>
        /// Remembers the project to delete, opens the dialog and loads what the deletion removes.
        /// </summary>
        /// <param name="project">The row of the project.</param>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>A task that completes when the impact is shown or has failed.</returns>
        private async Task OpenAsync(ProjectRowViewModel project, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(project);

            this.Project = project;
            this.Impact = null;
            this.Errors = [];
            this.IsOpen = true;

            await this.LoadImpactAsync(project, cancellationToken);
        }

        /// <summary>
        /// Cancels the load of the impact that is running, when the dialog closes or the ViewModel is disposed.
        /// </summary>
        private void CancelLoad()
        {
            this.loading?.Cancel();
        }

        /// <summary>
        /// Tells whether the confirm button may run: the impact is loaded and the policy does not block the deletion, or the
        /// impact failed to load and can be loaded again, and nothing runs.
        /// </summary>
        /// <returns><see langword="true" /> when the confirmation may run.</returns>
        private bool ComputeCanConfirm()
        {
            return !this.IsBusy && !this.IsLoadingImpact && (this.ImpactLoadFailed || this.Impact is not null && !this.Impact.IsBlocked);
        }

        /// <summary>
        /// Deletes the project, or loads the impact again when it could not be loaded.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the project is deleted, refused, or the impact is loaded.</returns>
        private async Task ConfirmAsync(CancellationToken cancellationToken)
        {
            if (this.Impact is null)
            {
                await this.LoadImpactAsync(this.Project, cancellationToken);
                return;
            }

            await this.SubmitAsync(token => this.projectService.DeleteProjectAsync(this.Project.Id, token), this.LogDeleteFailure, cancellationToken);
        }

        /// <summary>
        /// Loads what the deletion of the project removes, then shows it or the failure. A load that the disposal cancelled, or
        /// that another project has replaced, shows nothing.
        /// </summary>
        /// <param name="project">The row of the project.</param>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>A task that completes when the impact or the failure is shown.</returns>
        private async Task LoadImpactAsync(ProjectRowViewModel project, CancellationToken cancellationToken)
        {
            this.CancelLoad();
            using var load = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.DisposalToken);
            this.loading = load;
            this.Errors = [];
            this.ImpactLoadFailed = false;
            this.IsLoadingImpact = true;

            try
            {
                var result = await this.projectService.GetProjectDeletionImpactAsync(project.Id, load.Token);

                if (load.IsCancellationRequested || !ReferenceEquals(this.Project, project))
                {
                    return;
                }

                if (result.IsError)
                {
                    this.LogDeleteError(result.FirstError.Code);
                    this.ShowImpactFailure();
                    return;
                }

                this.Impact = result.Value;
            }
            catch (OperationCanceledException) when (load.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogDeleteFailure(exception);
                this.ShowImpactFailure();
            }
            finally
            {
                if (ReferenceEquals(this.loading, load))
                {
                    this.loading = null;
                    this.IsLoadingImpact = false;
                }
            }
        }

        /// <summary>
        /// Shows that the impact could not be loaded, so that the dialog offers to load it again.
        /// </summary>
        private void ShowImpactFailure()
        {
            this.Errors = [ImpactFailed];
            this.ImpactLoadFailed = true;
        }
    }
}
