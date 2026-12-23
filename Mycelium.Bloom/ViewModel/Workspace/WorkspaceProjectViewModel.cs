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
    /// Holds the project opened in the workspace, for the whole circuit, so that the page that opens it and the header that names
    /// it share one reading. The project and the organization it was opened from are named by the address of the workspace, so
    /// that a reload or a shared link opens them again; an organization that cannot be read only drops its crumb, because the
    /// project stays the one the user opened.
    /// </summary>
    public sealed partial class WorkspaceProjectViewModel : DisposableViewModel, IWorkspaceProjectViewModel
    {
        /// <summary>
        /// The route of the error page.
        /// </summary>
        private const string ErrorPath = "Error";

        /// <summary>
        /// The error kept when the opening fails in a way the services do not report, so that the page shows the error page instead
        /// of ending the circuit.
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
                Disposable.Create(() => this.opening?.Cancel())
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
        /// Gets a value indicating whether the address names a project that does not exist or that the account may not open, so
        /// that the page shows the not found page.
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
        /// Gets the command that opens the project named by the workspace address.
        /// </summary>
        public ReactiveCommand<WorkspaceProjectAddress, RxVoid> Open { get; }

        /// <summary>
        /// Forgets the opened project and stops an opening still waiting for the server, when the page that opened it is removed.
        /// </summary>
        public void Close()
        {
            this.opening?.Cancel();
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
            this.Close();

            using var opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            this.opening = opening;

            try
            {
                await this.ReadAsync(address, opening.Token);
            }
            catch (Exception exception)
            {
                if (!opening.IsCancellationRequested)
                {
                    this.Fail(exception);
                }
            }
            finally
            {
                if (this.opening == opening)
                {
                    this.opening = null;
                }
            }
        }

        /// <summary>
        /// Reads the project and the organization named by the address, as described by <see cref="OpenAsync" />. Each reading is
        /// checked against the token, so that a page removed while the server answers leaves nothing behind on this ViewModel.
        /// </summary>
        /// <param name="address">The values of the workspace address.</param>
        /// <param name="cancellationToken">The token that cancels the reading when the page is removed.</param>
        /// <returns>The completion of the reading.</returns>
        private async Task ReadAsync(WorkspaceProjectAddress address, CancellationToken cancellationToken)
        {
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
                this.Errors = project.Errors;
                this.IsNotFound = project.FirstError.Type is ErrorType.NotFound or ErrorType.Forbidden;
                this.LeavePath = this.IsNotFound ? null : ErrorPath;
                return;
            }

            if (!string.IsNullOrWhiteSpace(organizationSlug))
            {
                var context = await this.organizationService.GetOrganizationContextAsync(organizationSlug, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (!context.IsError)
                {
                    this.Organization = context.Value.Organization;
                    this.OrganizationPath = OrganizationRoutes.GetOrganizationPath(organizationSlug, OrganizationSection.Overview);
                }
            }

            this.Project = project.Value;
        }

        /// <summary>
        /// Logs an unexpected failure of the opening and keeps it as an unavailable server, so that the page shows the error page.
        /// </summary>
        /// <param name="exception">The failure of the opening.</param>
        private void Fail(Exception exception)
        {
            this.LogOpeningFailure(exception);
            this.Close();
            this.Errors = [OpenFailed];
            this.LeavePath = ErrorPath;
        }

        /// <summary>
        /// Logs an unexpected failure of the opening.
        /// </summary>
        /// <param name="exception">The failure of the opening.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The project of the workspace could not be opened.")]
        private partial void LogOpeningFailure(Exception exception);
    }
}
