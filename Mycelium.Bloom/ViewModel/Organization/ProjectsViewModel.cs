// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectsViewModel.cs" company="Starion Group S.A.">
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
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Loads the projects of the organization of the page once and holds them, the most recently updated first, with the
    /// failure of the load and the dialogs that create, archive and delete a project. The projects live in a source list that
    /// others can subscribe to or add to, and the rows mirror it.
    /// </summary>
    public sealed partial class ProjectsViewModel : ListLoadingViewModel<ProjectRowViewModel, Guid>, IProjectsViewModel
    {
        /// <summary>
        /// The identifier of the organization whose projects are listed.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// The slug of the organization whose projects are listed, which each row keeps in the address of the workspace.
        /// </summary>
        private readonly string organizationSlug;

        /// <summary>
        /// Provides the projects and what the account may do with them.
        /// </summary>
        private readonly IOrganizationProjectService projectService;

        /// <summary>
        /// Provides the current time, from which the last update of each project is told.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectsViewModel" /> class and starts loading the projects.
        /// </summary>
        /// <param name="context">
        /// The context of the organization whose projects are listed, resolved before the page that owns this ViewModel is shown.
        /// </param>
        /// <param name="projectService">The service that provides the projects.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="logger">The logger that receives a failure to load the projects.</param>
        /// <param name="createNewProjectDialog">The factory of the new project dialog, created only when the account may create a project.</param>
        /// <param name="createArchiveDialog">Creates the confirmation that archives a project.</param>
        /// <param name="createDeleteDialog">Creates the confirmation that deletes a project.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ProjectsViewModel(IOrganizationContextViewModel context, IOrganizationProjectService projectService, TimeProvider timeProvider, ILogger<ProjectsViewModel> logger, Func<INewProjectDialogViewModel> createNewProjectDialog, Func<IArchiveProjectDialogViewModel> createArchiveDialog, Func<IDeleteProjectDialogViewModel> createDeleteDialog)
            : base("projects", logger, row => row.Id)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(projectService);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(createNewProjectDialog);
            ArgumentNullException.ThrowIfNull(createArchiveDialog);
            ArgumentNullException.ThrowIfNull(createDeleteDialog);

            this.organizationId = context.Organization.Id;
            this.organizationSlug = context.Location.Slug;
            this.projectService = projectService;
            this.timeProvider = timeProvider;
            this.CanCreateProject = context.Capabilities is { CanCreateProject: true };
            this.OpenProjectCommand = ReactiveCommand.CreateFromObservable<ProjectRowViewModel, RxVoid>(row => this.OpenWorkspace.Handle(row.WorkspacePath));
            this.Disposables.AddRange([this.OpenProjectCommand, this.OpenProjectCommand.ThrownExceptions.Subscribe(exception => LogOpenFailure(logger, exception))]);
            this.ArchiveProject = this.AttachDialog<IArchiveProjectDialogViewModel, FunctionalProject>(createArchiveDialog, this.ShowArchived);
            this.DeleteProject = this.AttachDialog<IDeleteProjectDialogViewModel, Guid>(createDeleteDialog, this.RemoveRow);

            if (this.CanCreateProject)
            {
                this.NewProject = this.AttachDialog<INewProjectDialogViewModel, FunctionalProject>(createNewProjectDialog, this.ShowCreated);
            }

            this.BeginLoad();
        }

        /// <summary>
        /// Gets every project of the organization, which a later ViewModel can subscribe to or add the created project to.
        /// </summary>
        public ISourceList<ProjectRowViewModel> Projects => this.Source;

        /// <summary>
        /// Gets a value indicating whether the current account may create a project.
        /// </summary>
        public bool CanCreateProject { get; }

        /// <summary>
        /// Gets the dialog that creates a project, or <see langword="null" /> when the account may not create one.
        /// </summary>
        public INewProjectDialogViewModel NewProject { get; }

        /// <summary>
        /// Gets the confirmation that archives a project.
        /// </summary>
        public IArchiveProjectDialogViewModel ArchiveProject { get; }

        /// <summary>
        /// Gets the confirmation that deletes a project.
        /// </summary>
        public IDeleteProjectDialogViewModel DeleteProject { get; }

        /// <summary>
        /// Gets the request to open the modelling workspace at an address, which the view answers by navigating there.
        /// </summary>
        public Interaction<string, RxVoid> OpenWorkspace { get; } = new();

        /// <summary>
        /// Gets the command that opens the project of a row in the modelling workspace.
        /// </summary>
        public ReactiveCommand<ProjectRowViewModel, RxVoid> OpenProjectCommand { get; }

        /// <summary>
        /// Gets the projects of the organization as rows, the most recently updated first, told from one current time, each with
        /// what the account may do with it.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The rows, or the errors of the service.</returns>
        protected override async Task<ErrorOr<IReadOnlyList<ProjectRowViewModel>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            var reading = this.projectService.GetProjectsAsync(this.organizationId, cancellationToken);
            var reachingAccess = this.projectService.GetProjectAccessAsync(this.organizationId, cancellationToken);
            await Task.WhenAll(reading, reachingAccess);
            var projects = await reading;

            if (projects.IsError)
            {
                return projects.Errors;
            }

            var access = await reachingAccess;
            var now = this.timeProvider.GetUtcNow();

            return access.Then(entries => (IReadOnlyList<ProjectRowViewModel>)[.. projects.Value.OrderByDescending(project => project.UpdatedOn).Select(project => this.CreateRow(project, entries.FirstOrDefault(entry => entry.ProjectId == project.Id) ?? new ProjectAccess(project.Id, false, false), now))]);
        }

        /// <summary>
        /// Logs that a project could not be opened, because no view answered the request to open the workspace.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The project could not be opened.")]
        private static partial void LogOpenFailure(ILogger logger, Exception exception);

        /// <summary>
        /// Creates the row of a project with the entries of its menu.
        /// </summary>
        /// <param name="project">The project of the row.</param>
        /// <param name="access">What the current account may do with the project.</param>
        /// <param name="now">The current time, from which the last update is told.</param>
        /// <returns>The row.</returns>
        private ProjectRowViewModel CreateRow(FunctionalProject project, ProjectAccess access, DateTimeOffset now)
        {
            return new ProjectRowViewModel(project, access, now, this.organizationSlug, this.BuildActions);
        }

        /// <summary>
        /// Builds the entries of the menu of a row: Open project for every row, Archive and Delete only when the account may
        /// choose them, so that the menu never offers what the account may not do.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The entries.</returns>
        private List<RowAction<ProjectRowViewModel>> BuildActions(ProjectRowViewModel row)
        {
            List<RowAction<ProjectRowViewModel>> actions = [new("Open project", true, false, this.OpenProjectCommand)];

            if (row.CanArchive)
            {
                actions.Add(new("Archive…", true, false, this.ArchiveProject.OpenCommand));
            }

            if (row.CanDelete)
            {
                actions.Add(new("Delete…", true, true, this.DeleteProject.OpenCommand));
            }

            return actions;
        }

        /// <summary>
        /// Puts the created project first, as the most recently updated one, when the list is loaded; while it loads or after a
        /// failed load the next load brings it. Its creator administers it, so the account may archive and delete it.
        /// </summary>
        /// <param name="project">The created project.</param>
        private void ShowCreated(FunctionalProject project)
        {
            this.InsertLoadedRow(this.CreateRow(project, new ProjectAccess(project.Id, true, true), this.timeProvider.GetUtcNow()));
        }

        /// <summary>
        /// Replaces the row of an archived project by the project in its new state, in the same place.
        /// </summary>
        /// <param name="archived">The project in its new state.</param>
        private void ShowArchived(FunctionalProject archived)
        {
            if (this.Source.Items.FirstOrDefault(row => row.Id == archived.Id) is { } previous)
            {
                this.ReplaceRow(this.CreateRow(archived, previous.Access, this.timeProvider.GetUtcNow()));
            }
        }
    }
}
