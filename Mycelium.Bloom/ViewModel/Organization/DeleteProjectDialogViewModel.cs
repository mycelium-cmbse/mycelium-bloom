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
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Deletes a project: when the dialog opens it loads what the deletion removes, and the deletion runs only when the
    /// deletion policy allows it and the user has typed the name of the project.
    /// </summary>
    public sealed partial class DeleteProjectDialogViewModel : FormDialogViewModelBase<ProjectRowViewModel, Guid>, IDeleteProjectDialogViewModel
    {
        /// <summary>
        /// The error shown when what the deletion removes could not be loaded.
        /// </summary>
        private static readonly Error ImpactFailed = Error.Unexpected(ErrorCodes.Unavailable, "What the deletion removes could not be loaded.");

        /// <summary>
        /// Loads what the deletion removes and deletes the project.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// Receives the failures and the refusals of the load.
        /// </summary>
        private readonly ILogger<DeleteProjectDialogViewModel> logger;

        /// <summary>
        /// Holds the running load, so that a new load, a closed dialog or the disposal cancels it.
        /// </summary>
        private readonly SerialDisposable impactLoad = new();

        /// <summary>
        /// Holds whether loading what the deletion removes can be tried again now.
        /// </summary>
        private readonly ObservableAsPropertyHelper<bool> canRetry;

        /// <summary>
        /// Initializes a new instance of the <see cref="DeleteProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="projectService">The service that loads what the deletion removes and deletes the project.</param>
        /// <param name="logger">The logger that receives the failures and the refusals of the deletion.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public DeleteProjectDialogViewModel(IOrganizationProjectService projectService, ILogger<DeleteProjectDialogViewModel> logger)
            : base(logger, "project deletion")
        {
            ArgumentNullException.ThrowIfNull(projectService);

            this.projectService = projectService;
            this.logger = logger;
            this.RetryCommand = ReactiveCommand.Create(this.LoadImpact, this.WhenAnyValue(viewModel => viewModel.IsOpen, viewModel => viewModel.ImpactLoadFailed, viewModel => viewModel.IsLoadingImpact, (open, failed, loading) => open && failed && !loading));
            this.canRetry = this.RetryCommand.CanExecute.ToProperty(this, viewModel => viewModel.CanRetry, scheduler: ImmediateSequencer.Instance);
            this.Disposables.AddRange([this.impactLoad, this.RetryCommand, this.canRetry]);
            this.Disposables.Add(this.OpenCommand.Subscribe(_ => this.LoadImpact()));
            this.Disposables.Add(this.WhenAnyValue(viewModel => viewModel.IsOpen).Where(isOpen => !isOpen).Subscribe(_ => this.StopImpactLoad()));
            this.LogFailuresOf(this.RetryCommand);
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject, viewModel => viewModel.Impact, viewModel => viewModel.TypedName, (project, impact, typed) => project is { CanDelete: true } && impact is { IsBlocked: false } && string.Equals(typed, project.Name, StringComparison.Ordinal)));
        }

        /// <summary>
        /// Gets what the deletion removes, or <see langword="null" /> while it loads or when it could not be loaded.
        /// </summary>
        public ProjectDeletionImpact Impact
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes is loading.
        /// </summary>
        public bool IsLoadingImpact
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes could not be loaded.
        /// </summary>
        public bool ImpactLoadFailed
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets or sets the name that the user types to confirm; the deletion runs only when it equals the project name.
        /// </summary>
        public string TypedName
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets a value indicating whether loading what the deletion removes can be tried again now.
        /// </summary>
        public bool CanRetry => this.canRetry.Value;

        /// <summary>
        /// Gets the command that loads again what the deletion removes, after a failure.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> RetryCommand { get; }

        /// <summary>
        /// Deletes the project of the row.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the deleted project, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<Guid>> SendAsync(CancellationToken cancellationToken)
        {
            return this.projectService.DeleteProjectAsync(this.Subject.Id, cancellationToken);
        }

        /// <summary>
        /// Clears what the previous opening loaded and typed.
        /// </summary>
        protected override void Reset()
        {
            this.Impact = null;
            this.ImpactLoadFailed = false;
            this.TypedName = string.Empty;
        }

        /// <summary>
        /// Logs a load that failed without an answer.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "What the deletion of a project removes could not be loaded.")]
        private partial void LogImpactFailure(Exception exception);

        /// <summary>
        /// Logs the error code of a refused load.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "What the deletion of a project removes was refused: {Code}.")]
        private partial void LogImpactRefusal(string code);

        /// <summary>
        /// Starts loading what the deletion of the project of the row removes, which cancels the previous load.
        /// </summary>
        private void LoadImpact()
        {
            var project = this.Subject;
            this.impactLoad.Disposable = Observable.FromAsync(token => this.LoadImpactAsync(project, token)).Subscribe();
        }

        /// <summary>
        /// Loads what the deletion of a project removes; a failure is kept and can be tried again, a cancelled load shows
        /// nothing.
        /// </summary>
        /// <param name="project">The row of the project.</param>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>A task that completes when the answer is shown.</returns>
        private async Task LoadImpactAsync(ProjectRowViewModel project, CancellationToken cancellationToken)
        {
            this.Errors = [];
            this.ImpactLoadFailed = false;
            this.IsLoadingImpact = true;

            try
            {
                var result = await this.projectService.GetProjectDeletionImpactAsync(project.Id, cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (result.IsError)
                {
                    this.LogImpactRefusal(result.FirstError.Code);
                    this.ShowImpactFailure(result.Errors);
                    return;
                }

                this.Impact = result.Value;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogImpactFailure(exception);
                this.ShowImpactFailure([ImpactFailed]);
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    this.IsLoadingImpact = false;
                }
            }
        }

        /// <summary>
        /// Cancels the running load when the dialog closes, so that nothing it answers later is shown.
        /// </summary>
        private void StopImpactLoad()
        {
            this.impactLoad.Disposable = Disposable.Empty;
            this.IsLoadingImpact = false;
        }

        /// <summary>
        /// Keeps the failure of the load, so that the dialog shows it and offers to try again.
        /// </summary>
        /// <param name="errors">The errors of the server, or the error of a load that failed without an answer.</param>
        private void ShowImpactFailure(IReadOnlyList<Error> errors)
        {
            this.Errors = errors;
            this.ImpactLoadFailed = true;
        }
    }
}
