// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceLayout.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Layout
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;
    using System.Reactive.Threading.Tasks;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Components.UI.Organisms.WorkspaceShell;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.NavigationRail;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.Bloom.ViewModel.WorkspaceLayout;

    using ReactiveUI;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Composes the shared application frame for routed engineering-workspace pages.
    /// </summary>
    public sealed partial class WorkspaceLayout : LayoutComponentBase, IDisposable
    {
        /// <summary>
        /// Owns renderer-dispatched URL-context subscriptions for this layout instance.
        /// </summary>
        private readonly CompositeDisposable urlContextSubscriptions = new();

        /// <summary>
        /// Cancels a pending project opening when the workspace is left.
        /// </summary>
        private readonly CancellationTokenSource closing = new();

        /// <summary>
        /// A value indicating whether the shell currently reserves the collapsed navigation width.
        /// </summary>
        private bool isNavigationCollapsed = true;

        /// <summary>
        /// The stable focus-return target for the Properties region.
        /// </summary>
        private readonly string propertiesToggleId = $"properties-toggle-{Guid.NewGuid():N}";

        /// <summary>The generic shell rendered by this layout.</summary>
        private WorkspaceShell workspaceShell;

        /// <summary>The content-based minimum for this workspace's Properties header.</summary>
        private double propertiesMinimumWidth = DetailsPanelSizing.MinimumWidth;

        /// <summary>Applies presentation geometry without changing the user's preferred width.</summary>
        /// <param name="width">The measured minimum header width in CSS pixels.</param>
        private void HandlePropertiesMinimumWidthChanged(double width)
        {
            if (double.IsFinite(width))
            {
                this.propertiesMinimumWidth = Math.Clamp(Math.Ceiling(width), DetailsPanelSizing.MinimumWidth, DetailsPanelSizing.MaximumWidth);
            }
        }

        /// <summary>The routed component owning the current Browser reveal callback.</summary>
        private object browserRevealOwner;

        /// <summary>The composition-owned callback exposed in the Properties footer.</summary>
        private EventCallback<SysML2.NET.Core.POCO.Root.Elements.IElement> browserReveal;

        /// <summary>Gets the region preferences owned solely by this layout.</summary>
        private WorkspaceLayoutViewModel LayoutState { get; } = new();

        /// <summary>
        /// A value indicating whether final layout disposal has occurred.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// Gets or sets the project opened in the workspace, shared by all workspace pages and the header.
        /// </summary>
        [Inject]
        private IWorkspaceProjectViewModel ProjectViewModel { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the project named by the address, kept as text so that the ViewModel decides on a
        /// malformed one.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.ProjectParameter)]
        private string Project { get; set; }

        /// <summary>
        /// Gets or sets the slug of the organization the project was opened from, named by the address.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.OrganizationParameter)]
        private string Organization { get; set; }

        /// <summary>
        /// Gets or sets the navigation service used to reconcile the current route and presentation state.
        /// </summary>
        [Inject]
        private NavigationManager NavigationManager { get; set; }

        /// <summary>
        /// Gets or sets the shared selected-element authority reconciled from browser locations.
        /// </summary>
        [Inject]
        private IElementSelectionService ElementSelectionService { get; set; }

        /// <summary>
        /// Gets or sets the logger used for renderer-bound URL coordination failures.
        /// </summary>
        [Inject]
        private ILogger<WorkspaceLayout> Logger { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates navigation state owned by this workspace-layout instance.
        /// </summary>
        [Inject]
        private Func<INavigationRailViewModel> NavigationViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates URL context owned by this workspace-layout instance.
        /// </summary>
        [Inject]
        private Func<IWorkspaceUrlContextService> UrlContextServiceFactory { get; set; }

        /// <summary>
        /// Gets the navigation state owned by this workspace-layout instance.
        /// </summary>
        private INavigationRailViewModel NavigationViewModel { get; set; }

        /// <summary>
        /// Gets the URL context owned and cascaded by this workspace-layout instance.
        /// </summary>
        private IWorkspaceUrlContextService UrlContextService { get; set; }

        /// <summary>Registers or releases a routed component's existing Browser navigation handler.</summary>
        /// <param name="owner">The component owning the callback.</param>
        /// <param name="callback">The reveal callback, or an empty value when the owner is disposed.</param>
        private void RegisterBrowserReveal(object owner, EventCallback<SysML2.NET.Core.POCO.Root.Elements.IElement> callback)
        {
            if (this.isDisposed || !callback.HasDelegate && !ReferenceEquals(owner, this.browserRevealOwner))
            {
                return;
            }

            this.browserRevealOwner = callback.HasDelegate ? owner : null;
            this.browserReveal = callback;
            _ = this.InvokeAsync(this.StateHasChanged);
        }

        /// <summary>Reveals the chosen Browser and makes its workspace pane visible at compact widths.</summary>
        /// <param name="element">The canonical element requested by Properties.</param>
        /// <returns>The Browser reveal callback completion.</returns>
        private async Task ShowInBrowser(SysML2.NET.Core.POCO.Root.Elements.IElement element)
        {
            await this.browserReveal.InvokeAsync(element);

            if (!this.isDisposed)
            {
                this.workspaceShell?.RevealMainContent();
            }
        }

        /// <summary>
        /// Creates the layout-owned navigation state and initializes its width reservation.
        /// </summary>
        protected override void OnInitialized()
        {
            base.OnInitialized();

            ArgumentNullException.ThrowIfNull(this.NavigationManager);
            ArgumentNullException.ThrowIfNull(this.ElementSelectionService);
            ArgumentNullException.ThrowIfNull(this.Logger);
            ArgumentNullException.ThrowIfNull(this.NavigationViewModelFactory);
            ArgumentNullException.ThrowIfNull(this.UrlContextServiceFactory);

            var navigationViewModel = this.NavigationViewModelFactory()
                                      ?? throw new InvalidOperationException("The navigation ViewModel factory returned null.");

            IWorkspaceUrlContextService urlContextService = null;

            try
            {
                urlContextService = this.UrlContextServiceFactory()
                                    ?? throw new InvalidOperationException(
                                        "The URL context service factory returned null.");

                this.isNavigationCollapsed = navigationViewModel.PresentationMode switch
                {
                    NavigationRailPresentationMode.Expanded => false,
                    NavigationRailPresentationMode.Collapsed => true,
                    NavigationRailPresentationMode.ExpandOnHover => true,
                    _ => throw CreateInvalidPresentationModeException(navigationViewModel.PresentationMode)
                };

                this.NavigationViewModel = navigationViewModel;
                this.UrlContextService = urlContextService;
                this.ObserveUrlContext();

                this.urlContextSubscriptions.Add(this.ProjectViewModel
                    .WhenAnyValue(model => model.IsNotFound, model => model.LeavePath)
                    .DistinctUntilChanged()
                    .Skip(1)
                    .Select(decision => Observable.FromAsync(token => this.ApplyProjectNavigationAsync(decision, token)))
                    .Switch()
                    .Subscribe(_ => { }, exception => this.Logger.LogError(exception, "Workspace project navigation failed.")));

                this.urlContextSubscriptions.Add(this.LayoutState
                    .WhenAnyValue(state => state.PropertiesCollapsed, state => state.PropertiesWidth)
                    .Skip(1)
                    .Select(_ => Observable.FromAsync(() => this.InvokeAsync(() =>
                    {
                        if (!this.isDisposed)
                        {
                            this.StateHasChanged();
                        }
                    })))
                    .Concat()
                    .Subscribe(_ => { }, exception => this.Logger.LogError(exception, "Workspace region rendering failed.")));
            }
            catch
            {
                this.urlContextSubscriptions.Dispose();
                urlContextService?.Dispose();
                navigationViewModel.Dispose();

                throw;
            }
        }

        /// <summary>
        /// Reconciles navigation selection whenever routed body content changes.
        /// </summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            this.NavigationViewModel.ReconcileSelection(this.GetNormalizedCurrentRoute());
        }

        /// <summary>
        /// Supplies the current workspace address to the scoped project ViewModel.
        /// </summary>
        /// <returns>The completion of the opening.</returns>
        protected override Task OnParametersSetAsync() =>
            this.ProjectViewModel.Open.Execute(new WorkspaceProjectAddress(this.Project, this.Organization)).ToTask(this.closing.Token);

        /// <summary>
        /// Closes the project and releases the navigation state owned by this layout instance.
        /// </summary>
        public void Dispose()
        {
            if (this.isDisposed)
            {
                return;
            }

            this.isDisposed = true;
            this.urlContextSubscriptions.Dispose();
            this.closing.Cancel();
            this.closing.Dispose();
            this.ProjectViewModel.Close();
            this.UrlContextService?.Dispose();
            this.NavigationViewModel?.Dispose();
        }

        /// <summary>
        /// Connects URL-derived state and navigation requests to the Blazor renderer boundary.
        /// </summary>
        private void ObserveUrlContext()
        {
            this.urlContextSubscriptions.Add(
                this.UrlContextService.Restorations
                    .Select(restoration =>
                    {
                        var roots = this.ProjectViewModel.ModelRoots;
                        var sourceUri = this.NavigationManager.Uri;
                        var sourceEntryState = this.NavigationManager.HistoryEntryState;
                        return Observable.FromAsync(cancellationToken => this.ApplyRestorationAsync(restoration, sourceUri, sourceEntryState, roots, cancellationToken));
                    })
                    .Concat()
                    .Subscribe(
                        _ => { },
                        exception => this.Logger.LogError(
                            exception,
                            "Workspace URL restoration stopped unexpectedly.")));

            this.urlContextSubscriptions.Add(
                this.UrlContextService.NavigationRequests
                    .Select(uri =>
                    {
                        var roots = this.ProjectViewModel.ModelRoots;
                        var sourceUri = this.NavigationManager.Uri;
                        var sourceEntryState = this.NavigationManager.HistoryEntryState;
                        return Observable.FromAsync(cancellationToken => this.ApplyNavigationRequestAsync(uri, sourceUri, sourceEntryState, roots, cancellationToken));
                    })
                    .Concat()
                    .Subscribe(
                        _ => { },
                        exception => this.Logger.LogError(
                            exception,
                            "Workspace URL navigation stopped unexpectedly.")));
        }

        /// <summary>
        /// Applies the current project navigation decision on the renderer unless a newer result or reset has superseded it.
        /// </summary>
        /// <param name="decision">The navigation state published by the project ViewModel.</param>
        /// <param name="cancellationToken">Cancels queued navigation when the result changes or the layout is disposed.</param>
        /// <returns>The completion of the renderer dispatch.</returns>
        private Task ApplyProjectNavigationAsync((bool IsNotFound, string LeavePath) decision, CancellationToken cancellationToken)
        {
            return this.InvokeAsync(() =>
            {
                if (this.isDisposed || cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (decision.IsNotFound)
                {
                    this.NavigationManager.NotFound();
                }
                else if (decision.LeavePath is { } leavePath)
                {
                    this.NavigationManager.NavigateTo(leavePath, replace: true);
                }
            });
        }

        /// <summary>
        /// Applies one resolved browser selection through the renderer dispatcher.
        /// </summary>
        /// <param name="restoration">The resolved URL context.</param>
        /// <param name="sourceUri">The location that produced this restoration.</param>
        /// <param name="sourceEntryState">The originating browser history entry metadata.</param>
        /// <param name="roots">The model publication that originated this request.</param>
        /// <param name="cancellationToken">Cancels work after subscription disposal.</param>
        /// <returns>A task representing renderer dispatch.</returns>
        private Task ApplyRestorationAsync(WorkspaceUrlContextRestoration restoration, string sourceUri, string sourceEntryState,
            IReadOnlyList<IElement> roots, CancellationToken cancellationToken)
        {
            return this.InvokeAsync(() =>
            {
                if (!this.isDisposed && !cancellationToken.IsCancellationRequested
                    && ReferenceEquals(roots, this.ProjectViewModel.ModelRoots)
                    && sourceUri == this.NavigationManager.Uri && sourceEntryState == this.NavigationManager.HistoryEntryState)
                {
                    this.ElementSelectionService.SelectedElement = restoration.SelectedElement;
                    this.ElementSelectionService.InspectedElement = restoration.InspectedElement;
                }
            });
        }

        /// <summary>
        /// Applies one selected-element URI update without leaving Blazor client routing.
        /// </summary>
        /// <param name="uri">The absolute replacement URI.</param>
        /// <param name="sourceUri">The location that produced this replacement request.</param>
        /// <param name="sourceEntryState">The originating browser history entry metadata.</param>
        /// <param name="roots">The model publication that originated this request.</param>
        /// <param name="cancellationToken">Cancels work after subscription disposal.</param>
        /// <returns>A task representing renderer dispatch.</returns>
        private Task ApplyNavigationRequestAsync(string uri, string sourceUri, string sourceEntryState,
            IReadOnlyList<IElement> roots, CancellationToken cancellationToken)
        {
            return this.InvokeAsync(() =>
            {
                if (!this.isDisposed
                    && !cancellationToken.IsCancellationRequested
                    && ReferenceEquals(roots, this.ProjectViewModel.ModelRoots)
                    && sourceUri == this.NavigationManager.Uri && sourceEntryState == this.NavigationManager.HistoryEntryState
                    && !string.Equals(uri, this.NavigationManager.Uri, StringComparison.Ordinal))
                {
                    this.NavigationManager.NavigateTo(uri, new NavigationOptions
                    {
                        ReplaceHistoryEntry = true,
                        HistoryEntryState = this.UrlContextService.PrepareNavigationRequest(uri)
                    });
                }
            });
        }

        /// <summary>
        /// Updates the shell's persistent navigation-width reservation.
        /// </summary>
        /// <param name="isCollapsed">Whether the rail reserves its collapsed width.</param>
        private void HandleNavigationLayoutCollapsedChanged(bool isCollapsed)
        {
            this.isNavigationCollapsed = isCollapsed;
        }

        /// <summary>
        /// Toggles the workspace inspector visibility.
        /// </summary>
        private void ToggleDetailsPanel()
        {
            this.LayoutState.PropertiesCollapsed = !this.LayoutState.PropertiesCollapsed;

            if (!this.LayoutState.PropertiesCollapsed)
            {
                this.workspaceShell?.RevealRightPanel();
            }
        }

        /// <summary>Reveals Properties only for an explicit composition-owned user intent.</summary>
        private void RevealProperties()
        {
            if (!this.isDisposed)
            {
                this.LayoutState.PropertiesCollapsed = false;
                this.workspaceShell?.RevealRightPanel();
            }
        }

        /// <summary>Retains a user-selected width without storing responsive geometry.</summary>
        /// <param name="width">The preferred Properties panel width in pixels.</param>
        private void HandlePropertiesWidthChanged(double width) => this.LayoutState.PropertiesWidth = width;

        /// <summary>
        /// Gets the accessible action label for the workspace inspector toggle.
        /// </summary>
        /// <returns>The action performed by the toggle.</returns>
        private string GetDetailsPanelToggleLabel()
        {
            return this.LayoutState.PropertiesCollapsed ? "Expand Properties" : "Collapse Properties";
        }

        /// <summary>
        /// Gets the icon representing the workspace inspector toggle action.
        /// </summary>
        /// <returns>The Lucide icon name.</returns>
        private string GetDetailsPanelToggleIconName()
        {
            return this.LayoutState.PropertiesCollapsed ? "panel-right-open" : "panel-right-close";
        }

        /// <summary>
        /// Gets the current application-relative route without query, fragment, or trailing separators.
        /// </summary>
        /// <returns>The normalized route used by the navigation ViewModel.</returns>
        private string GetNormalizedCurrentRoute()
        {
            var absoluteUri = this.NavigationManager.ToAbsoluteUri(this.NavigationManager.Uri);
            var relativePath = this.NavigationManager.ToBaseRelativePath(absoluteUri.GetLeftPart(UriPartial.Path));
            var trimmedPath = relativePath.Trim('/');

            return string.IsNullOrEmpty(trimmedPath) ? "workspace/modeling" : trimmedPath;
        }

        /// <summary>
        /// Creates the exception used when a presentation mode is unsupported.
        /// </summary>
        /// <param name="presentationMode">The unsupported presentation mode.</param>
        /// <returns>The exception describing the unsupported presentation mode.</returns>
        private static ArgumentOutOfRangeException CreateInvalidPresentationModeException(
            NavigationRailPresentationMode presentationMode)
        {
            return new ArgumentOutOfRangeException(nameof(presentationMode), presentationMode, null);
        }
    }
}
