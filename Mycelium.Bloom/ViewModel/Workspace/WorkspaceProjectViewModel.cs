// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Workspace
{
    using System.Reactive.Disposables;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK.REST;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    using SysML2.NET.Core.POCO.Root.Elements;

    using SySML2.NET.REST;

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    /// <summary>
    /// Opens each distinct workspace address supplied by the layout and shares the resulting project with the header.
    /// If the organization cannot be read, the project remains open without an organization breadcrumb.
    /// </summary>
    public sealed partial class WorkspaceProjectViewModel : DisposableViewModel, IWorkspaceProjectViewModel
    {
        /// <summary>
        /// The route of the error page.
        /// </summary>
        private const string ErrorPath = "Error";

        /// <summary>
        /// The error that lets the layout navigate to the error page after an unexpected opening failure.
        /// </summary>
        private static readonly Error OpenFailed = Error.Unexpected(ErrorCodes.Unavailable, "The project could not be opened.");

        /// <summary>
        /// The session that reads the opened project from the server.
        /// </summary>
        private readonly ISessionService sessionService;

        /// <summary>The selection borrowed by all views in this circuit.</summary>
        private readonly IElementSelectionService selection;

        /// <summary>The connection on which the current opening began.</summary>
        private IPsmApiClient openingClient;

        /// <summary>The identity verified at publication, read by the SDK submission queue.</summary>
        private volatile LoadedBranch loadedBranch;

        /// <summary>Identifies the session target for which the workspace has published roots.</summary>
        /// <param name="Client">The original connection identity.</param>
        /// <param name="Target">The project and branch verified when loading completed.</param>
        private sealed record LoadedBranch(IPsmApiClient Client, (Guid ProjectId, Guid BranchId) Target);

        /// <summary>
        /// The service that reads the organization the project was opened from.
        /// </summary>
        private readonly IOrganizationContextService organizationService;

        /// <summary>
        /// The logger that keeps the unexpected failures of an opening for diagnosis.
        /// </summary>
        private readonly ILogger<WorkspaceProjectViewModel> logger;

        /// <summary>
        /// The cancellation of the opening still waiting for the server, which <see cref="Close" />, a later opening and the
        /// disposal stop.
        /// </summary>
        private CancellationTokenSource opening;

        /// <summary>
        /// The last address requested by the layout, retained until the workspace closes.
        /// </summary>
        private WorkspaceProjectAddress requestedAddress;

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkspaceProjectViewModel" /> class.
        /// </summary>
        /// <param name="sessionService">The session that reads the opened project from the server.</param>
        /// <param name="organizationService">The service that reads the organization the project was opened from.</param>
        /// <param name="selection">The circuit selection cleared when retiring a model.</param>
        /// <param name="logger">The logger that keeps the unexpected failures of an opening for diagnosis.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public WorkspaceProjectViewModel(ISessionService sessionService, IOrganizationContextService organizationService,
            IElementSelectionService selection, ILogger<WorkspaceProjectViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(sessionService);
            ArgumentNullException.ThrowIfNull(organizationService);
            ArgumentNullException.ThrowIfNull(logger);

            this.selection = selection ?? throw new ArgumentNullException(nameof(selection));
            this.sessionService = sessionService;
            this.organizationService = organizationService;
            this.logger = logger;
            this.Open = ReactiveCommand.CreateFromTask<WorkspaceProjectAddress>(this.OpenAsync);

            this.Disposables.AddRange([
                this.Open,
                this.Open.ThrownExceptions.Subscribe(this.Fail),
                Disposable.Create(this.Close)
            ]);
        }

        /// <summary>
        /// Gets the errors of the last opening: a project the server does not know, or a server that cannot be reached.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets the opened project, or <see langword="null" /> before it is read or after the workspace is left.
        /// </summary>
        public Project Project
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the organization the project was opened from, or <see langword="null" /> when it was opened from the Home page or
        /// the organization cannot be read.
        /// </summary>
        public Organization Organization
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the address of the overview of <see cref="Organization" />, or <see langword="null" /> without one.
        /// </summary>
        public string OrganizationPath
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether the layout should show the not found page because the project is missing or inaccessible.
        /// </summary>
        public bool IsNotFound
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the page to leave for in place of the workspace: the start page when no connection is open, the error page when
        /// the server cannot be reached, or <see langword="null" /> to stay.
        /// </summary>
        public string LeavePath
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that opens a changed workspace address and ignores repeats, including while the request is pending.
        /// </summary>
        public ReactiveCommand<WorkspaceProjectAddress, RxVoid> Open { get; }

        /// <summary>
        /// Cancels the pending request and forgets the project and its address so the same address can be opened again.
        /// </summary>
        public void Close() => this.ChangeAddress(null, null);

        /// <summary>Gets the assembled model roots, empty for an empty branch or null while unavailable.</summary>
        public IReadOnlyList<IElement> ModelRoots
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Checks the connection and active branch against the published opening.</summary>
        /// <param name="context">The session context of the operation.</param>
        /// <returns>Whether the operation still targets the open model.</returns>
        public bool IsCurrent(ISessionContext context) => this.loadedBranch is { } loaded
            && ReferenceEquals(loaded.Client, context.Client) && context.CurrentBranch == loaded.Target;

        /// <summary>
        /// Replaces the opening and clears its previous result before observers can react to the new address.
        /// </summary>
        /// <param name="address">The requested address, or <see langword="null" /> when leaving the workspace.</param>
        /// <param name="request">The new opening's cancellation source, or <see langword="null" /> when closing.</param>
        private void ChangeAddress(WorkspaceProjectAddress address, CancellationTokenSource request)
        {
            var previous = this.opening;
            this.opening = request;
            this.requestedAddress = address;

            using (this.DelayChangeNotifications())
            {
                this.ClearProject();
                previous?.Cancel();
            }
        }

        /// <summary>
        /// Clears the previous result without forgetting the requested address.
        /// </summary>
        private void ClearProject()
        {
            this.loadedBranch = null;
            this.openingClient = null;
            this.ModelRoots = null;
            this.Project = null;
            this.Organization = null;
            this.OrganizationPath = null;
            this.IsNotFound = false;
            this.LeavePath = null;
            this.Errors = [];
            this.selection.InspectedElement = null;
            this.selection.SelectedElement = null;
        }

        /// <summary>
        /// Opens the addressed project and its default branch once per connection.
        /// </summary>
        /// <param name="address">The values of the workspace address.</param>
        /// <param name="cancellationToken">The token of the command, which <see cref="Close" /> joins to stop the reading.</param>
        /// <returns>The completion of the reading.</returns>
        private async Task OpenAsync(WorkspaceProjectAddress address, CancellationToken cancellationToken)
        {
            var previous = this.requestedAddress;
            if (address == previous)
            {
                var client = this.openingClient;
                if (client is null || ReferenceEquals(client, await this.GetClientAsync(cancellationToken))
                    || !ReferenceEquals(previous, this.requestedAddress) || cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }

            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                this.ChangeAddress(address, request);
                await this.ReadAsync(address, request.Token);
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested)
                {
                    this.Fail(exception);
                }
            }
            finally
            {
                if (this.opening == request)
                {
                    this.opening = null;
                }
            }
        }

        /// <summary>
        /// Reads the project and organization, checking for cancellation after each request before updating the shared state.
        /// </summary>
        /// <param name="address">The values of the workspace address.</param>
        /// <param name="cancellationToken">The token that cancels the request when the layout is disposed or a newer opening supersedes it.</param>
        /// <returns>The completion of the reading.</returns>
        private async Task ReadAsync(WorkspaceProjectAddress address, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (address?.Project is null)
            {
                return;
            }

            if (!Guid.TryParse(address.Project, out var projectId) || projectId == Guid.Empty)
            {
                this.IsNotFound = true;
                return;
            }

            var organizationSlug = address.Organization;

            if (this.sessionService.ServerAddress is null)
            {
                this.LeavePath = WorkspaceRoutes.GetConnectionPath(projectId, organizationSlug);
                return;
            }

            var client = await this.GetClientAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            this.openingClient = client;

            var project = await this.sessionService.GetProjectAsync(projectId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (project.IsError)
            {
                using (this.DelayChangeNotifications())
                {
                    this.Errors = project.Errors;
                    this.IsNotFound = project.FirstError.Type is ErrorType.NotFound or ErrorType.Forbidden;
                    this.LeavePath = this.IsNotFound ? null : ErrorPath;
                }

                return;
            }

            Organization organization = null;

            if (!string.IsNullOrWhiteSpace(organizationSlug))
            {
                var context = await this.organizationService.GetOrganizationContextAsync(organizationSlug, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (!context.IsError)
                {
                    organization = context.Value.Organization;
                }
            }

            var model = await this.LoadModelAsync(client, projectId, project.Value, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (model.IsError)
            {
                using (this.DelayChangeNotifications())
                {
                    this.Errors = model.Errors;
                    this.LeavePath = ErrorPath;
                }

                return;
            }

            using (this.DelayChangeNotifications())
            {
                this.ModelRoots = Array.AsReadOnly(model.Value);
                this.Organization = organization;
                this.OrganizationPath = organization is null ? null : OrganizationRoutes.GetOrganizationPath(organizationSlug, OrganizationSection.Overview);
                this.Project = project.Value;
                this.loadedBranch = new LoadedBranch(client, (projectId, project.Value.DefaultBranch));
            }
        }

        /// <summary>Captures the SDK connection identity without keeping the callback context.</summary>
        /// <param name="token">Cancels the opening.</param>
        /// <returns>The active client or null after retirement.</returns>
        private async Task<IPsmApiClient> GetClientAsync(CancellationToken token)
        {
            IPsmApiClient client = null;
            var result = await this.sessionService.ExecuteAsync((context, _) =>
            {
                client = context.Client;
                return Task.CompletedTask;
            }, token);

            return result.IsError ? null : client;
        }

        /// <summary>Loads the default branch and reads its canonical roots in the same ordered operation.</summary>
        /// <param name="client">The connection that requested the project.</param>
        /// <param name="projectId">The requested project identity.</param>
        /// <param name="project">The returned metadata.</param>
        /// <param name="cancellationToken">Cancels admission and retrieval.</param>
        /// <returns>The borrowed roots or a model-loading error.</returns>
        private async Task<ErrorOr<IElement[]>> LoadModelAsync(IPsmApiClient client, Guid projectId, Project project, CancellationToken cancellationToken)
        {
            if (client is null || project?.Id != projectId || project.DefaultBranch == Guid.Empty)
            {
                return OpenFailed;
            }

            var result = await this.sessionService.MutateAsync<IElement[]>(async (context, token) =>
            {
                if (!ReferenceEquals(client, context.Client))
                {
                    return OpenFailed;
                }

                await context.LoadBranchHead(projectId, project.DefaultBranch, token);
                token.ThrowIfCancellationRequested();

                if (context.CurrentBranch != (projectId, project.DefaultBranch))
                {
                    return OpenFailed;
                }

                return context.Assembler.Cache.Values.Select(entry => entry.Value)
                    .Where(element => element.OwningRelationship is null && element is not IRelationship { OwningRelatedElement: not null })
                    .OrderBy(element => element.Id).ToArray();
            }, cancellationToken);

            return result.IsError || ReferenceEquals(client, await this.GetClientAsync(cancellationToken)) ? result : OpenFailed;
        }

        /// <summary>
        /// Logs an unexpected opening failure and directs the layout to the error page.
        /// </summary>
        /// <param name="exception">The failure of the opening.</param>
        private void Fail(Exception exception)
        {
            this.LogOpeningFailure(exception);

            using (this.DelayChangeNotifications())
            {
                this.ClearProject();
                this.Errors = [OpenFailed];
                this.LeavePath = ErrorPath;
            }
        }

        /// <summary>
        /// Logs an unexpected failure of the opening.
        /// </summary>
        /// <param name="exception">The failure of the opening.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The project of the workspace could not be opened.")]
        private partial void LogOpeningFailure(Exception exception);
    }
}
