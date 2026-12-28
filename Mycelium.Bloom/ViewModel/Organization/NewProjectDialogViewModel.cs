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
    using System.Reactive.Disposables;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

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
        /// The logger that receives the failures of the defaults.
        /// </summary>
        private readonly ILogger<NewProjectDialogViewModel> logger;

        /// <summary>
        /// The identifier of the organization that receives the project.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Holds the refusal of the name.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> nameError;

        /// <summary>
        /// Cancels the read of the defaults when the dialog is disposed.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="NewProjectDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization page.</param>
        /// <param name="projectService">The service that creates the project.</param>
        /// <param name="settingsService">The service that provides the organization defaults.</param>
        /// <param name="logger">The logger that receives the failures.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public NewProjectDialogViewModel(IOrganizationContextViewModel context, IOrganizationProjectService projectService, IOrganizationSettingsService settingsService, ILogger<NewProjectDialogViewModel> logger)
            : base(logger, "project creation")
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(projectService);
            ArgumentNullException.ThrowIfNull(settingsService);

            this.projectService = projectService;
            this.settingsService = settingsService;
            this.logger = logger;
            this.organizationId = context.Organization.Id;
            this.OrganizationName = context.Organization.Name;
            this.nameError = this.FieldError(ErrorFields.Name, this.WhenAnyValue(viewModel => viewModel.Name)).ToProperty(this, viewModel => viewModel.NameError, scheduler: ImmediateSequencer.Instance);
            this.OpenCommand = ReactiveCommand.CreateFromTask(this.OpenAsync, this.WhenAnyValue(viewModel => viewModel.IsOpen, isOpen => !isOpen));
            this.Disposables.AddRange([this.disposal, this.nameError, this.OpenCommand]);
            this.LogFailuresOf(this.OpenCommand);
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Name, viewModel => viewModel.DefaultBranch, (name, branch) => !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(branch)));
        }

        /// <summary>
        /// Gets the name of the organization that receives the project.
        /// </summary>
        public string OrganizationName { get; }

        /// <summary>
        /// Gets or sets the name of the project.
        /// </summary>
        public string Name
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets or sets the description of the project, possibly empty.
        /// </summary>
        public string Description
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets or sets the mode of the project.
        /// </summary>
        public ProjectMode Mode
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether branching is on for the project.
        /// </summary>
        public bool IsBranchingEnabled
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        } = true;

        /// <summary>
        /// Gets a value indicating whether branching was on in the organization defaults when the dialog opened.
        /// </summary>
        public bool IsBranchingDefault
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = true;

        /// <summary>
        /// Gets or sets the name of the default branch.
        /// </summary>
        public string DefaultBranch
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = DefaultBranchName;

        /// <summary>
        /// Gets the refusal of the name, such as a name that another project of the organization has, or <see langword="null" />.
        /// </summary>
        public Error? NameError => this.nameError.Value;

        /// <summary>
        /// Gets the command that reads the organization defaults, resets the values and opens the dialog.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Creates the project with the values typed, trimmed.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The created project, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<FunctionalProject>> SendAsync(CancellationToken cancellationToken)
        {
            var request = new NewProjectRequest(this.Name.Trim(), this.Description.Trim(), this.Mode, this.IsBranchingEnabled, this.DefaultBranch.Trim());

            return this.projectService.CreateProjectAsync(this.organizationId, request, cancellationToken);
        }

        /// <summary>
        /// Puts back the values of a new project, with branching as the organization defaults say.
        /// </summary>
        protected override void Reset()
        {
            this.Name = string.Empty;
            this.Description = string.Empty;
            this.Mode = ProjectMode.Regular;
            this.DefaultBranch = DefaultBranchName;
            this.IsBranchingEnabled = this.IsBranchingDefault;
        }

        /// <summary>
        /// Logs defaults that could not be read.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The organization defaults could not be read; branching stays on.")]
        private partial void LogSettingsFailure(Exception exception);

        /// <summary>
        /// Logs the error code of refused defaults.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The organization defaults were refused: {Code}; branching stays on.")]
        private partial void LogSettingsError(string code);

        /// <summary>
        /// Reads the organization defaults, then resets the values and opens the dialog; defaults that cannot be read leave
        /// branching on.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the read.</param>
        /// <returns>A task that completes when the dialog is open, or at once when the read was cancelled.</returns>
        private async Task OpenAsync(CancellationToken cancellationToken)
        {
            using var read = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.disposal.Token);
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

            this.IsBranchingDefault = branchingByDefault;
            this.Open();
        }
    }
}
