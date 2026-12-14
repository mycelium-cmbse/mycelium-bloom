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
    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.ViewModel.DetailsPanel;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
    using Mycelium.Bloom.ViewModel.Hypha;
    using Mycelium.Bloom.ViewModel.NavigationRail;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;
    using Mycelium.Bloom.ViewModel.WorkspaceEditor;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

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
            /// Configures forwarded headers from the optional trusted reverse proxy and validates its address at startup.
            /// </summary>
            /// <param name="configuration">The application configuration containing the reverse proxy address.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            public IServiceCollection AddReverseProxyOptions(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                var knownProxyValue = configuration["ReverseProxy:KnownProxy"];
                var isKnownProxyValid = IPAddress.TryParse(knownProxyValue, out var knownProxy);

                services.AddOptions<ForwardedHeadersOptions>()
                    .Configure(options =>
                    {
                        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                        options.RequireHeaderSymmetry = true;

                        if (isKnownProxyValid)
                        {
                            options.KnownProxies.Add(knownProxy);
                        }
                    })
                    .Validate(
                        _ => string.IsNullOrWhiteSpace(knownProxyValue) || isKnownProxyValid,
                        "ReverseProxy:KnownProxy must be a valid IP address.")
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
            /// Adds the project of a model server: options, the reader of the server and the model of one circuit. Without the
            /// <c>ServerModel</c> section, Bloom shows its sample model as before.
            /// </summary>
            /// <param name="configuration">The application configuration containing the optional ServerModel section.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> or <paramref name="configuration" /> is
            /// <see langword="null" />.
            /// </exception>
            public IServiceCollection AddServerModelServices(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.AddOptions<ServerModelOptions>()
                    .Bind(configuration.GetSection(ServerModelOptions.SectionName))
                    .Validate(
                        options => (options.Server is null && options.Project == Guid.Empty)
                                   || (options.IsConfigured && options.Server.IsAbsoluteUri && (options.Server.Scheme == Uri.UriSchemeHttp || options.Server.Scheme == Uri.UriSchemeHttps)),
                        $"{ServerModelOptions.SectionName}:{nameof(ServerModelOptions.Server)} must be an absolute http or https address, given with {ServerModelOptions.SectionName}:{nameof(ServerModelOptions.Project)}.")
                    .Validate(
                        options => options.RefreshInterval > TimeSpan.Zero,
                        $"{ServerModelOptions.SectionName}:{nameof(ServerModelOptions.RefreshInterval)} must be positive.")
                    .ValidateOnStart();

                services.TryAddScoped<ISerializer, Serializer>();
                services.AddHttpClient<IServerProjectReader, ServerProjectReader>();
                services.TryAddSingleton(TimeProvider.System);
                services.AddScoped<IProjectModelService, ProjectModelService>();

                return services;
            }

            /// <summary>
            /// Adds the Hypha chat: validated options, the AG-UI and MCP Apps clients of Fabric, the panel state of one circuit and
            /// the factory of the ViewModels of its apps.
            /// </summary>
            /// <param name="configuration">The application configuration containing the Hypha section.</param>
            /// <returns>The original service collection for continued registration chaining.</returns>
            /// <exception cref="ArgumentNullException">
            /// Thrown when <paramref name="services" /> or <paramref name="configuration" /> is
            /// <see langword="null" />.
            /// </exception>
            public IServiceCollection AddHyphaServices(IConfiguration configuration)
            {
                ArgumentNullException.ThrowIfNull(services);
                ArgumentNullException.ThrowIfNull(configuration);

                services.AddOptions<HyphaOptions>()
                    .Bind(configuration.GetSection(HyphaOptions.SectionName))
                    .Validate(
                        options => options.Endpoint is { IsAbsoluteUri: true } endpoint && (endpoint.Scheme == Uri.UriSchemeHttp || endpoint.Scheme == Uri.UriSchemeHttps),
                        $"{HyphaOptions.SectionName}:{nameof(HyphaOptions.Endpoint)} must be an absolute http or https address.")
                    .ValidateOnStart();

                services.AddHttpClient<IHyphaClient, HyphaClient>(ConfigureFabricClient);
                services.AddHttpClient<IFabricAppClient, FabricAppClient>(ConfigureFabricClient);

                services.TryAddSingleton(TimeProvider.System);
                services.AddScoped<IHyphaPanelViewModel, HyphaPanelViewModel>();
                services.AddScoped<Func<HyphaApp, IMcpAppViewModel>>(serviceProvider =>
                    app => ActivatorUtilities.CreateInstance<McpAppViewModel>(serviceProvider, app));

                return services;

                // An answer, or a trade-off asked by an app, lasts for as long as Fabric works on it: Fabric stops a silent language model itself.
                static void ConfigureFabricClient(IServiceProvider serviceProvider, HttpClient httpClient)
                {
                    var endpoint = serviceProvider.GetRequiredService<IOptions<HyphaOptions>>().Value.Endpoint;
                    httpClient.BaseAddress = endpoint.AbsoluteUri.EndsWith('/') ? endpoint : new Uri($"{endpoint.AbsoluteUri}/");
                    httpClient.Timeout = Timeout.InfiniteTimeSpan;
                }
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
                services.AddScoped<IWorkspaceProjectService, WorkspaceProjectService>();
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
                        serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateOverviewForRoot(root)), typeof(DiagramCanvas))
                {
                    CreateProjection = root => serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateOverviewForRoot(root)
                });
                services.AddScoped(serviceProvider => new DiagramEditorDescriptor("open-general-full", "General View full (preview)", "general-view-full",
                    root => serviceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(
                        serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateFullForRoot(root)), typeof(DiagramCanvas))
                {
                    CreateProjection = root => serviceProvider.GetRequiredService<IGeneralViewProjector>().CreateFullForRoot(root)
                });
                services.TryAddScoped<DiagramEditorRegistry>();

                return services;
            }
        }
    }
}
