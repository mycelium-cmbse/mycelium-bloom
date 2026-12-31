// ------------------------------------------------------------------------------------------------
// <copyright file="ServiceCollectionExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using System.Net;

    using Blazor.Diagrams;

    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.AspNetCore.HttpOverrides;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Components.UI.Organisms.Diagram;
    using Mycelium.Bloom.Components.UI.Organisms.Diagram.Tools;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Core.Organization.Placeholder;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.ViewModel.Common;
    using Mycelium.Bloom.ViewModel.DetailsPanel;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
    using Mycelium.Bloom.ViewModel.Home;
    using Mycelium.Bloom.ViewModel.NavigationRail;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;
    using Mycelium.Bloom.ViewModel.Session;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.Bloom.ViewModel.WorkspaceEditor;
    using Mycelium.SDK.REST;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

    using SySML2.NET.REST;

    /// <summary>
    /// Provides dependency-injection registration extensions for Mycelium Bloom application services.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Defines service registration extensions for an <see cref="IServiceCollection" />.
        /// </summary>
        /// <param name="services">The service collection to configure.</param>
        extension(IServiceCollection services)
        {
            /// <summary>
            /// Configures forwarded headers from the optional trusted reverse proxy address or network and validates both at startup.
            /// </summary>
            /// <param name="configuration">The application configuration containing the reverse proxy address or network.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            public IServiceCollection AddReverseProxyOptions(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                var knownProxyValue = configuration["ReverseProxy:KnownProxy"];
                var isKnownProxyValid = IPAddress.TryParse(knownProxyValue, out var knownProxy);
                var knownNetworkValue = configuration["ReverseProxy:KnownNetwork"];
                var isKnownNetworkValid = System.Net.IPNetwork.TryParse(knownNetworkValue, out var knownNetwork);

                services.AddOptions<ForwardedHeadersOptions>()
                    .Configure(options =>
                    {
                        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                        options.RequireHeaderSymmetry = true;

                        if (isKnownProxyValid)
                        {
                            options.KnownProxies.Add(knownProxy);
                        }

                        if (isKnownNetworkValid)
                        {
                            options.KnownIPNetworks.Add(knownNetwork);
                        }
                    })
                    .Validate(
                        _ => string.IsNullOrWhiteSpace(knownProxyValue) || isKnownProxyValid,
                        "ReverseProxy:KnownProxy must be a valid IP address.")
                    .Validate(
                        _ => string.IsNullOrWhiteSpace(knownNetworkValue) || isKnownNetworkValid,
                        "ReverseProxy:KnownNetwork must be a valid CIDR network.")
                    .ValidateOnStart();

                return services;
            }

            /// <summary>
            /// Adds, binds, and validates the Workspace Editor options required during application startup.
            /// </summary>
            /// <param name="configuration">
            /// The application configuration containing the Workspace Editor section.
            /// </param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> or <paramref name="configuration" /> is
            /// <see langword="null" />.
            /// </exception>
            public IServiceCollection AddWorkspaceEditorOptions(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.AddOptions<WorkspaceEditorOptions>()
                    .Bind(configuration.GetSection(WorkspaceEditorOptions.SectionName))
                    .Validate(
                        options => options.MaximumGroupCount >= 1,
                        $"{WorkspaceEditorOptions.SectionName}:{nameof(WorkspaceEditorOptions.MaximumGroupCount)} must be at least 1.")
                    .ValidateOnStart();

                return services;
            }

            /// <summary>
            /// Adds, binds and validates the documentation and support links of the deployment, and the footer that shows them
            /// with the version of the running build.
            /// </summary>
            /// <param name="configuration">The application configuration containing the product links section.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> or <paramref name="configuration" /> is <see langword="null" />.
            /// </exception>
            public IServiceCollection AddProductFooter(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.AddOptions<ProductLinksOptions>().Bind(configuration.GetSection(ProductLinksOptions.SectionName)).Validate(options => Uri.TryReadServerAddress(options.DocumentationUri?.OriginalString, out _) && Uri.TryReadServerAddress(options.SupportUri?.OriginalString, out _), $"{ProductLinksOptions.SectionName}:{nameof(ProductLinksOptions.DocumentationUri)} and {nameof(ProductLinksOptions.SupportUri)} must be absolute http or https addresses without a user name or a password.").ValidateOnStart();
                services.AddSingleton<IProductFooterViewModel, ProductFooterViewModel>();

                return services;
            }

            /// <summary>
            /// Adds the Mycelium Bloom application services to the provided service collection.
            /// </summary>
            /// <returns>The configured service collection.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> is <see langword="null" />.
            /// </exception>
            public IServiceCollection AddApplicationServices()
            {
                ArgumentNullException.ThrowIfNull(services);

                services.TryAddScoped<ICommitService, CommitService>();
                services.TryAddScoped<ITransactionService, TransactionService>();
                services.TryAddScoped<ITransactionLifetime>(provider => provider.GetRequiredService<ITransactionService>());
                services.TryAddEnumerable(ServiceDescriptor.Scoped<CircuitHandler, SessionCircuitHandler>());
                services.AddDiagramServices();
                services.AddScoped<IDragSession, DragSession>();
                services.AddScoped<Func<IDiagramViewModel, DiagramDropZoneViewModel>>(serviceProvider =>
                    target => new DiagramDropZoneViewModel(serviceProvider.GetRequiredService<IDragSession>(), target));

                services.AddScoped<IAssembler, Assembler>();
                services.AddScoped<IDeSerializer, DeSerializer>();
                services.AddScoped<IModelLoaderService, ModelLoaderService>();
                services.AddScoped<IElementIdResolver, ElementIdResolver>();
                services.AddScoped<ContextAwareService>();
                services.AddScoped<IContextAwareService>(
                    serviceProvider => serviceProvider.GetRequiredService<ContextAwareService>());
                services.AddScoped<IElementSelectionService>(
                    serviceProvider => serviceProvider.GetRequiredService<ContextAwareService>());
                services.AddScoped<Func<IProjectBrowserViewModel>>(serviceProvider =>
                    () => ActivatorUtilities.CreateInstance<ProjectBrowserViewModel>(serviceProvider));
                services.AddScoped<Func<IDetailsPanelViewModel>>(serviceProvider =>
                    () => ActivatorUtilities.CreateInstance<DetailsPanelViewModel>(serviceProvider));
                services.AddSingleton<INavigationRailItemProvider, NavigationRailItemProvider>();
                services.AddScoped<Func<INavigationRailViewModel>>(serviceProvider =>
                    () => ActivatorUtilities.CreateInstance<NavigationRailViewModel>(serviceProvider));
                services.AddScoped<Func<IWorkspaceUrlContextService>>(serviceProvider =>
                    () => ActivatorUtilities.CreateInstance<WorkspaceUrlContextService>(serviceProvider));
                services.AddScoped<Func<IWorkspaceEditorViewModel>>(serviceProvider =>
                    () => ActivatorUtilities.CreateInstance<WorkspaceEditorViewModel>(serviceProvider));

                return services;
            }

            /// <summary>Registers extensible diagram projection, typed rendering and caller-owned ViewModel factories.</summary>
            /// <remarks>Caller edge policies precede built-in policies at equal SDK specificity, regardless of DI registration order.</remarks>
            /// <returns>The supplied service collection.</returns>
            /// <exception cref="ArgumentNullException">The service collection is null.</exception>
            public IServiceCollection AddDiagramServices()
            {
                ArgumentNullException.ThrowIfNull(services);
                services.TryAddEnumerable(ServiceDescriptor.Singleton<IDiagramNodeFactory, PackageDiagramNodeFactory>());
                services.TryAddEnumerable(ServiceDescriptor.Singleton<IDiagramNodeFactory, CommentDiagramNodeFactory>());
                services.TryAddEnumerable(ServiceDescriptor.Singleton<IDiagramNodeFactory, ShellDiagramNodeFactory>());
                services.TryAddSingleton<IDiagramLayout, GridDiagramLayout>();

                var defaultEdgeFactories = DiagramEdgeFactories.CreateDefault();

                foreach (var factory in defaultEdgeFactories)
                {
                    services.AddSingleton(factory);
                }

                services.TryAddScoped<IGeneralViewProjector>(serviceProvider => new GeneralViewProjector(
                    serviceProvider.GetServices<IDiagramNodeFactory>(),
                    serviceProvider.GetServices<IDiagramEdgeFactory>().OrderBy(factory => defaultEdgeFactories.Contains(factory, ReferenceEqualityComparer.Instance)),
                    serviceProvider.GetRequiredService<IDiagramLayout>()));
                services.TryAddScoped<IDiagramElementProjector>(provider => provider.GetRequiredService<IGeneralViewProjector>());
                services.AddSingleton(new DiagramNodeComponentRegistration(typeof(DiagramShellPresentation), typeof(DiagramShellNode)));
                services.AddSingleton(new DiagramNodeComponentRegistration(typeof(DiagramPackagePresentation), typeof(DiagramPackageNode)));
                services.AddSingleton(new DiagramNodeComponentRegistration(typeof(DiagramCommentPresentation), typeof(DiagramCommentNode)));
                services.TryAddSingleton<DiagramNodeComponentRegistry>();
                services.TryAddSingleton<IDiagramToolCatalogue, DiagramToolCatalogue>();
                services.TryAddSingleton<IDiagramToolRuntimeProvider, DiagramToolRuntimeProvider>();
                services.TryAddSingleton(DiagramToolDefaults.Layout);
                services.AddSingleton(new DiagramToolDefinition(DiagramToolDefaults.Move, "Move", "mouse-pointer-2")
                {
                    AllowsSelection = true,
                    AllowsElementDrop = true,
                    AllowsResize = true,
                    Tooltip = "Select / Move"
                });
                services.AddSingleton(new DiagramToolDefinition(DiagramToolDefaults.Pan, "Pan", "hand")
                {
                    CapturesNestedInput = true,
                    Tooltip = "Pan (hold Space for temporary navigation)"
                });
                services.AddSingleton(new DiagramToolRuntimeRegistration(DiagramToolDefaults.Move, (context, _) => new MoveDiagramTool(context)));
                services.AddSingleton(new DiagramToolRuntimeRegistration(DiagramToolDefaults.Pan, (context, _) => new PanDiagramTool(context)));
                services.TryAddSingleton<Func<IObservable<bool>, IDiagramToolState>>(serviceProvider =>
                {
                    var catalogue = serviceProvider.GetRequiredService<IDiagramToolCatalogue>();
                    var layout = serviceProvider.GetRequiredService<DiagramToolLayout>();
                    return editingPolicy => new DiagramToolState(catalogue, layout, editingPolicy);
                });
                services.TryAddSingleton<Func<BlazorDiagram, IDiagramViewModel, DiagramPointerBehavior>>(serviceProvider =>
                {
                    var runtimes = serviceProvider.GetRequiredService<IDiagramToolRuntimeProvider>();
                    return (diagram, owner) => new DiagramPointerBehavior(diagram, owner, runtimes);
                });
                services.TryAddSingleton<Func<IDiagramViewModel, IDiagramRenderer>>(serviceProvider =>
                {
                    var createPointer = serviceProvider.GetRequiredService<Func<BlazorDiagram, IDiagramViewModel, DiagramPointerBehavior>>();
                    return owner => new DiagramRenderer(owner, createPointer);
                });

                services.TryAddScoped<Func<DiagramProjection, IDiagramViewModel>>(serviceProvider =>
                    projection => ActivatorUtilities.CreateInstance<DiagramViewModel>(serviceProvider, projection));

                services.AddScoped(serviceProvider => new DiagramEditorDescriptor("open-general-view", "General View", "general-view",
                    root => serviceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(
                        serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateOverviewForRoot(root)), typeof(DiagramCanvas)));
                services.AddScoped(serviceProvider => new DiagramEditorDescriptor("open-general-full", "General View full (preview)", "general-view-full",
                    root => serviceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(
                        serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateFullForRoot(root)), typeof(DiagramCanvas)));
                services.TryAddScoped<DiagramEditorRegistry>();

                return services;
            }

            /// <summary>
            /// Binds the organization options and registers the mocked data of the circuit, the organization services, which
            /// answer with it, the ViewModels of the organization context and of its header, one of each per circuit (the layout, the header
            /// and the page content must share the same context, which a transient registration would split in three), and
            /// the factories of the projects and members page ViewModels, which build one ViewModel per page instance, and of the
            /// pending invitations block, one per members page, of the settings page and its cards, and of the account
            /// organizations, one per account page, and the shared time provider. Replacing a placeholder service changes this registration only.
            /// </summary>
            /// <param name="configuration">The application configuration containing the organization section.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> or <paramref name="configuration" /> is <see langword="null" />.
            /// </exception>
            public IServiceCollection AddOrganizationServices(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.Configure<OrganizationOptions>(configuration.GetSection(OrganizationOptions.SectionName));
                services.AddScoped<IMockedDataService, MockedDataService>();
                services.AddScoped<IOrganizationContextService, PlaceholderOrganizationContextService>();
                services.AddScoped<IOrganizationContextViewModel, OrganizationContextViewModel>();
                services.AddScoped<IOrganizationHeaderViewModel, OrganizationHeaderViewModel>();
                services.AddScoped<IOrganizationProjectService, PlaceholderOrganizationProjectService>();
                services.AddScoped<IOrganizationSettingsService, PlaceholderOrganizationSettingsService>();
                services.AddScoped<Func<INewProjectDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<NewProjectDialogViewModel>(serviceProvider));
                services.AddScoped<Func<IArchiveProjectDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<ArchiveProjectDialogViewModel>(serviceProvider));
                services.AddScoped<Func<IDeleteProjectDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<DeleteProjectDialogViewModel>(serviceProvider));
                services.AddScoped<Func<IProjectsViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<ProjectsViewModel>(serviceProvider));
                services.AddScoped<IOrganizationMemberService, PlaceholderOrganizationMemberService>();
                services.AddScoped<Func<IMembersViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<MembersViewModel>(serviceProvider));
                services.AddScoped<IOrganizationInvitationService, PlaceholderOrganizationInvitationService>();
                services.AddScoped<Func<IPendingInvitationsViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<PendingInvitationsViewModel>(serviceProvider));
                services.AddScoped<Func<IInviteMemberDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<InviteMemberDialogViewModel>(serviceProvider));
                services.AddScoped<Func<IChangeMemberRoleDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<ChangeMemberRoleDialogViewModel>(serviceProvider));
                services.AddScoped<Func<ICancelInvitationDialogViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<CancelInvitationDialogViewModel>(serviceProvider));
                services.AddScoped<Func<IOrganizationSettingsViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<OrganizationSettingsViewModel>(serviceProvider));
                services.AddScoped(serviceProvider => new SettingsSectionFactories(settings => ActivatorUtilities.CreateInstance<OrganizationPoliciesViewModel>(serviceProvider, settings), settings => ActivatorUtilities.CreateInstance<ProjectDefaultsViewModel>(serviceProvider, settings)));
                services.AddScoped<IAccountOrganizationService, PlaceholderAccountOrganizationService>();
                services.AddScoped<Func<IAccountOrganizationsViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<AccountOrganizationsViewModel>(serviceProvider));
                services.TryAddSingleton(TimeProvider.System);

                return services;
            }

            /// <summary>
            /// Registers the session of the SysML2.NET REST client and the session service of the Mycelium SDK that holds it, one
            /// per circuit so that every page of the user works against the same server, and the factories of the start page, Home
            /// page ViewModels, each of which builds one ViewModel per instance of its view, and the project opened in the workspace,
            /// one per circuit so that the workspace layout opens the project once and the header reads the same state. The session
            /// assembles the server's model in an assembler of its own, not the circuit's <see cref="IAssembler" />, because
            /// closing the session drops what it assembled and must not drop the locally loaded libraries. The session sends its
            /// requests through the <see cref="HttpClient" /> named after it, whose timeout is the
            /// <see cref="ServerConnectionOptions.RequestTimeout" /> of the deployment's configuration, so that the start page
            /// reports a server that does not answer instead of waiting for the hundred seconds of the default client.
            /// </summary>
            /// <param name="configuration">The application configuration that holds the session settings.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
            public IServiceCollection AddSessionServices(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.AddOptions<ServerConnectionOptions>().Bind(configuration.GetSection(ServerConnectionOptions.SectionName)).Validate(options => options.RequestTimeout > TimeSpan.Zero, $"{ServerConnectionOptions.SectionName}:{nameof(ServerConnectionOptions.RequestTimeout)} must be a positive duration.").ValidateOnStart();
                services.AddHttpClient(nameof(Session)).ConfigureHttpClient((serviceProvider, client) => client.Timeout = serviceProvider.GetRequiredService<IOptions<ServerConnectionOptions>>().Value.RequestTimeout);
                services.AddScoped<ISession>(serviceProvider => new Session(serviceProvider.GetRequiredService<IHttpClientFactory>(), new DeSerializer(), new Serializer(), new Assembler(), serviceProvider.GetRequiredService<ILoggerFactory>()));
                services.AddScoped<ISessionService, SessionService>();
                services.AddScoped<Func<IConnectViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<ConnectViewModel>(serviceProvider));
                services.AddScoped<Func<IServerSessionGateViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<ServerSessionGateViewModel>(serviceProvider));
                services.AddScoped<Func<IHomeViewModel>>(serviceProvider => () => ActivatorUtilities.CreateInstance<HomeViewModel>(serviceProvider));
                services.AddScoped<IWorkspaceProjectViewModel, WorkspaceProjectViewModel>();

                return services;
            }
        }
    }
}
