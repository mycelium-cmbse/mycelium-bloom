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
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK.REST;

    using ReactiveUI;
    using ReactiveUI.Primitives;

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
        /// <param name="logger">The logger that keeps the unexpected failures of an opening for diagnosis.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public WorkspaceProjectViewModel(ISessionService sessionService, IOrganizationContextService organizationService, ILogger<WorkspaceProjectViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(sessionService);
            ArgumentNullException.ThrowIfNull(organizationService);
            ArgumentNullException.ThrowIfNull(logger);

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
            this.Project = null;
            this.Organization = null;
            this.OrganizationPath = null;
            this.IsNotFound = false;
            this.LeavePath = null;
            this.Errors = [];
        }

        /// <summary>
        /// Reads the project named by the address from the server of the open connection and, when it was opened from an
        /// organization, reads that organization. Without a project in the address the workspace opens its sample model.
        /// </summary>
        /// <param name="address">The values of the workspace address.</param>
        /// <param name="cancellationToken">The token of the command, which <see cref="Close" /> joins to stop the reading.</param>
        /// <returns>The completion of the reading.</returns>
        private async Task OpenAsync(WorkspaceProjectAddress address, CancellationToken cancellationToken)
        {
            if (address == this.requestedAddress)
            {
                return;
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

            if (!Guid.TryParse(address.Project, out var projectId))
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

            using (this.DelayChangeNotifications())
            {
                this.Organization = organization;
                this.OrganizationPath = organization is null ? null : OrganizationRoutes.GetOrganizationPath(organizationSlug, OrganizationSection.Overview);
                this.Project = project.Value;
            }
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
