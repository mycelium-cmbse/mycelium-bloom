// ------------------------------------------------------------------------------------------------
// <copyright file="NewProjectDialogViewModel.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Drives the dialog that creates a project. It reads the organization defaults when it opens, creates the project through
    /// <see cref="IOrganizationProjectService" /> and publishes the created project; a refused creation is kept in
    /// <see cref="FormDialogViewModelBase{TResult}.Errors" />.
    /// </summary>
    public sealed partial class NewProjectDialogViewModel : FormDialogViewModelBase<FunctionalProject>, INewProjectDialogViewModel
    {
        /// <summary>
        /// The name that a new project gives to its default branch.
        /// </summary>
        private const string DefaultBranchName = "main";

        /// <summary>
        /// The service that creates the project.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// The service that provides the organization defaults.
        /// </summary>
        private readonly IOrganizationSettingsService settingsService;

        /// <summary>
        /// The logger that receives the failures of the commands and of the services.
        /// </summary>
        private readonly ILogger<NewProjectDialogViewModel> logger;

        /// <summary>
        /// The identifier of the organization that receives the project.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Initializes a new instance of the <see cref="NewProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization page.</param>
        /// <param name="projectService">The service that creates the project.</param>
        /// <param name="settingsService">The service that provides the organization defaults.</param>
        /// <param name="logger">The logger that receives the failures.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public NewProjectDialogViewModel(IOrganizationContextViewModel context, IOrganizationProjectService projectService, IOrganizationSettingsService settingsService, ILogger<NewProjectDialogViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(projectService);
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(logger);

            this.projectService = projectService;
            this.settingsService = settingsService;
            this.logger = logger;
            this.organizationId = context.Organization.Id;
            this.OrganizationName = context.Organization.Name;

            var canCreate = this.WhenAnyValue(model => model.Name, model => model.DefaultBranch, model => model.IsBusy, (name, branch, busy) => !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(branch) && !busy);
            this.OpenCommand = ReactiveCommand.CreateFromTask(this.OpenAsync);
            this.CreateCommand = ReactiveCommand.CreateFromTask(this.CreateAsync, canCreate);

            this.Disposables.AddRange([this.OpenCommand, this.CreateCommand]);
            this.Disposables.Add(this.CreateCommand.CanExecute.Subscribe(value => this.CanCreate = value));
            this.Disposables.Add(this.WhenAnyValue(model => model.Name).Skip(1).Subscribe(_ => this.ClearNameError()));
            this.Disposables.Add(this.WhenAnyValue(model => model.Errors).Subscribe(errors => this.NameError = errors.Where(error => error.Field == ErrorFields.Name).Select(error => (Error?)error).FirstOrDefault()));
            this.Disposables.Add(Observable.Merge(this.OpenCommand.ThrownExceptions, this.CreateCommand.ThrownExceptions).Subscribe(this.LogCommandFailure));
        }

        /// <inheritdoc />
        public string OrganizationName { get; }

        /// <inheritdoc />
        public string Name
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <inheritdoc />
        public string Description
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <inheritdoc />
        public ProjectMode Mode
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool IsBranchingEnabled
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        } = true;

        /// <inheritdoc />
        public bool IsBranchingDefault
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = true;

        /// <inheritdoc />
        public string DefaultBranch
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = DefaultBranchName;

        /// <inheritdoc />
        public bool CanCreate
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public Error? NameError
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public IObservable<FunctionalProject> Created => this.Results;

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> CreateCommand { get; }

        /// <inheritdoc />
        protected override bool CanSubmit => true;

        /// <inheritdoc />
        protected override bool IsShownAtField(Error error)
        {
            return error.Field == ErrorFields.Name;
        }

        /// <inheritdoc />
        protected override void HandleRefusal(Error error)
        {
            this.LogCreateError(error.Code);
        }

        /// <summary>
        /// Logs the failure to create a project.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The project could not be created.")]
        private partial void LogCreateFailure(Exception exception);

        /// <summary>
        /// Logs the failure to read the organization defaults.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The organization defaults could not be read; branching stays on.")]
        private partial void LogSettingsFailure(Exception exception);

        /// <summary>
        /// Logs a refusal to read the organization defaults.
        /// </summary>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The organization defaults were refused: {Code}; branching stays on.")]
        private partial void LogSettingsError(string code);

        /// <summary>
        /// Logs a refusal to create the project.
        /// </summary>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The project creation was refused: {Code}.")]
        private partial void LogCreateError(string code);

        /// <summary>
        /// Logs the failure of a command of the dialog.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "A command of the new project dialog failed.")]
        private partial void LogCommandFailure(Exception exception);

        /// <summary>
        /// Reads the organization defaults, resets the values and opens the dialog. The defaults stay on when they cannot be read.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the read.</param>
        /// <returns>A task that completes when the dialog is open.</returns>
        private async Task OpenAsync(CancellationToken cancellationToken)
        {
            using var read = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.DisposalToken);
            var branchingByDefault = true;

            try
            {
                var settings = await this.settingsService.GetSettingsAsync(this.organizationId, read.Token);

                if (settings.IsError)
                {
                    this.LogSettingsError(settings.FirstError.Code);
                }
                else
                {
                    branchingByDefault = settings.Value.BranchingEnabled;
                }
            }
            catch (OperationCanceledException) when (read.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogSettingsFailure(exception);
            }

            if (read.IsCancellationRequested)
            {
                return;
            }

            this.Name = string.Empty;
            this.Description = string.Empty;
            this.Mode = ProjectMode.Regular;
            this.DefaultBranch = DefaultBranchName;
            this.Errors = [];
            this.IsBranchingDefault = branchingByDefault;
            this.IsBranchingEnabled = branchingByDefault;
            this.IsOpen = true;
        }

        /// <summary>
        /// Creates the project and closes the dialog, or keeps the refusal in the errors.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the answer is shown.</returns>
        private Task CreateAsync(CancellationToken cancellationToken)
        {
            var request = new NewProjectRequest(this.Name.Trim(), this.Description.Trim(), this.Mode, this.IsBranchingEnabled, this.DefaultBranch.Trim());

            return this.SubmitAsync(token => this.projectService.CreateProjectAsync(this.organizationId, request, token), this.LogCreateFailure, cancellationToken);
        }

        /// <summary>
        /// Removes the refusal that belongs to the name field once the name changes.
        /// </summary>
        private void ClearNameError()
        {
            if (this.Errors.Any(error => error.Field == ErrorFields.Name))
            {
                this.Errors = [.. this.Errors.Where(error => error.Field != ErrorFields.Name)];
            }
        }
    }
}
