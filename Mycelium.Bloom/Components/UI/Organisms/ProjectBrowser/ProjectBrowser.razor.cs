// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectBrowser.razor.cs" company="Starion Group S.A.">
// 
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
// 
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.ProjectBrowser
{
    using System.Reactive;
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using DynamicData.Binding;

    using Microsoft.AspNetCore.Components;
    using Microsoft.JSInterop;

    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;

    /// <summary>
    /// Renders a reusable tree browser for a loaded SysML project model.
    /// </summary>
    /// <remarks>
    /// Synchronous disposal is inherited from ReactiveComponentBase and releases subscriptions through Dispose(bool).
    /// DisposeAsync also releases the JavaScript registration without blocking synchronous callers.
    /// </remarks>
    public sealed partial class ProjectBrowser : BloomReactiveComponentBase<IProjectBrowserViewModel>, IAsyncDisposable
    {
        /// <summary>
        /// The DOM tree whose focus belongs only to this Browser.
        /// </summary>
        private ElementReference treeRoot;

        /// <summary>The last inspection scrolled in this tree, without DOM focus changes.</summary>
        private IProjectBrowserNodeViewModel scrolledInspection;

        /// <summary>Gets or sets whether this visible Browser follows Properties inspection.</summary>
        [Parameter]
        public bool FollowInspection { get; set; }

        /// <summary>Gets or sets the workspace-owned Browser navigation boundary.</summary>
        [CascadingParameter]
        public IWorkspaceUrlContextService UrlContext { get; set; }

        /// <summary>
        /// The collocated tree keyboard and focus module.
        /// </summary>
        private IJSObjectReference treeModule;

        /// <summary>
        /// The shared in-flight module import, including disposal during initialization.
        /// </summary>
        private Task treeInitialization;

        /// <summary>
        /// Replaces the collection-change subscription when the caller supplies another ViewModel.
        /// </summary>
        private readonly SerialDisposable collectionChangesSubscription = new();

        /// <summary>
        /// The presentation-only reset signal for the search assistant's transient draft.
        /// </summary>
        private int searchAssistantDraftResetVersion;

        /// <summary>
        /// A value indicating whether the component has been disposed.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// A value indicating whether this rendered browser's transient search assistant is open.
        /// </summary>
        private bool isSearchAssistantOpen;

        /// <summary>
        /// The ViewModel whose observable collections currently drive rendering.
        /// </summary>
        private IProjectBrowserViewModel observedViewModel;

        /// <summary>
        /// Gets the caller-supplied ViewModel required by this component.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the Project Browser ViewModel has not been supplied.
        /// </exception>
        private IProjectBrowserViewModel RequiredViewModel =>
            this.ViewModel
            ?? throw new InvalidOperationException($"{nameof(ProjectBrowser)} requires an {nameof(IProjectBrowserViewModel)}.");

        /// <summary>
        /// Gets or sets the callback invoked when the selected node changes.
        /// </summary>
        [Parameter]
        public EventCallback<ProjectBrowserNodeViewModel> SelectedNodeChanged { get; set; }

        /// <summary>
        /// Gets or sets the browser runtime used for local DOM focus.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>Gets or sets the logger for interrupted tree cleanup.</summary>
        [Inject]
        private ILogger<ProjectBrowser> Logger { get; set; }

        /// <summary>
        /// Releases local DOM listeners and the module without disposing the caller's ViewModel.
        /// </summary>
        /// <returns>The asynchronous resource cleanup.</returns>
        public async ValueTask DisposeAsync()
        {
            this.Dispose();

            try
            {
                if (this.treeInitialization != null)
                {
                    await this.treeInitialization;
                }

                if (this.treeModule is { } module)
                {
                    this.treeModule = null;

                    await this.ReleaseTreeModuleAsync(module, true);
                }
            }
            catch (JSDisconnectedException)
            {
                // The circuit ended before browser cleanup could complete.
            }
            catch (ObjectDisposedException)
            {
                // The browser reference was already released during initialization.
            }
            catch (OperationCanceledException exception)
            {
                this.Logger.LogWarning(exception, "Project browser initialization was cancelled during cleanup.");
            }
        }

        /// <summary>
        /// Connects rendering to the observable collections exposed by the current ViewModel.
        /// </summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            if (!ReferenceEquals(this.observedViewModel, this.ViewModel) && this.observedViewModel is not null)
            {
                this.observedViewModel.IsInspectionActive = false;
            }

            if (this.ViewModel is not null)
            {
                this.ViewModel.IsInspectionActive = this.FollowInspection;
            }

            if (ReferenceEquals(this.observedViewModel, this.ViewModel))
            {
                return;
            }

            this.observedViewModel = this.ViewModel;
            this.collectionChangesSubscription.Disposable = this.ViewModel is null
                ? Disposable.Empty
                : Observable.Merge(
                        this.ViewModel.RootNodes.ToObservableChangeSet().Skip(1).Select(_ => Unit.Default),
                        this.ViewModel.AvailableElementTypes.ToObservableChangeSet().Skip(1).Select(_ => Unit.Default),
                        this.ViewModel.SelectedElementTypes.ToObservableChangeSet().Skip(1).Select(_ => Unit.Default))
                    .Select(_ => Observable.FromAsync(() => this.InvokeAsync(this.StateHasChanged)))
                    .Concat()
                    .Subscribe();
        }

        /// <summary>
        /// Initializes the configured project browser ViewModel.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        protected override async Task OnInitializedAsync()
        {
            if (this.isDisposed)
            {
                return;
            }

            var viewModel = this.RequiredViewModel;

            if (viewModel.IsLoaded
                || viewModel.IsLoading
                || !string.IsNullOrWhiteSpace(viewModel.ErrorMessage))
            {
                return;
            }

            try
            {
                await viewModel.InitializeAsync(CancellationToken.None);
            }
            catch (Exception)
            {
                // The ViewModel owns genuine loading errors; this boundary protects the Blazor circuit.
            }
        }

        /// <summary>
        /// Registers local keyboard behavior after the loaded tree has rendered.
        /// </summary>
        /// <param name="firstRender">Whether this is the component's first render.</param>
        /// <returns>The module initialization and root registration.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (this.isDisposed || string.IsNullOrEmpty(this.treeRoot.Id))
            {
                return;
            }

            this.treeInitialization ??= this.InitializeTreeModuleAsync();
            await this.treeInitialization;

            if (!this.isDisposed && this.treeModule is { } module)
            {
                await module.InvokeVoidAsync("registerTree", this.treeRoot);
                var inspected = this.FollowInspection ? this.RequiredViewModel.InspectedNode : null;
                if (!ReferenceEquals(inspected, this.scrolledInspection))
                {
                    this.scrolledInspection = inspected;
                    if (inspected is not null)
                    {
                        await module.InvokeVoidAsync("scrollInspectionIntoView", this.treeRoot);
                    }
                }
            }
        }

        /// <summary>
        /// Releases component-owned reactive subscriptions.
        /// </summary>
        /// <param name="disposing">
        /// <see langword="true" /> to release managed resources; otherwise, <see langword="false" />.
        /// </param>
        protected override void Dispose(bool disposing)
        {
            if (this.isDisposed)
            {
                return;
            }

            this.isDisposed = true;
            if (this.observedViewModel is not null)
            {
                this.observedViewModel.IsInspectionActive = false;
            }
            this.isSearchAssistantOpen = false;
            this.collectionChangesSubscription.Dispose();

            base.Dispose(disposing);
        }

        /// <summary>
        /// Imports the module without retaining a resource created after disposal.
        /// </summary>
        /// <returns>The import operation.</returns>
        private async Task InitializeTreeModuleAsync()
        {
            var module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Organisms/ProjectBrowser/ProjectBrowser.razor.js");

            if (this.isDisposed && module != null)
            {
                await this.ReleaseTreeModuleAsync(module, false);
            }
            else
            {
                this.treeModule = module;
            }
        }

        /// <summary>Releases the browser reference even when detaching the tree listeners fails.</summary>
        /// <param name="module">The module owned by this tree.</param>
        /// <param name="registered">Whether the module was available for tree registration.</param>
        /// <returns>Completion of the browser cleanup attempt.</returns>
        private async ValueTask ReleaseTreeModuleAsync(IJSObjectReference module, bool registered)
        {
            try
            {
                await using (module)
                {
                    if (registered)
                    {
                        await module.InvokeVoidAsync("disposeTree", this.treeRoot);
                    }
                }
            }
            catch (Exception exception) when (exception is JSDisconnectedException or ObjectDisposedException)
            {
                this.Logger.LogDebug(exception, "The browser was unavailable during tree cleanup.");
            }
            catch (Exception exception) when (exception is JSException or OperationCanceledException)
            {
                this.Logger.LogWarning(exception, "Could not release project browser resources.");
            }
        }

        /// <summary>
        /// Gets the final CSS class list applied to the project browser.
        /// </summary>
        /// <returns>The project browser CSS class list.</returns>
        private string GetCssClass()
        {
            var cssClass = this.BuildRootCssClass("mb-project-browser");

            return cssClass;
        }

        /// <summary>
        /// Checks whether the loading state should be rendered.
        /// </summary>
        /// <returns>A value indicating whether the loading state should be shown.</returns>
        private bool ShouldShowLoadingState()
        {
            var viewModel = this.RequiredViewModel;

            return viewModel.IsLoading
                   || (!viewModel.IsLoaded && string.IsNullOrWhiteSpace(viewModel.ErrorMessage));
        }

        /// <summary>
        /// Checks whether the error state should be rendered.
        /// </summary>
        /// <returns>A value indicating whether the error state should be shown.</returns>
        private bool ShouldShowErrorState()
        {
            return !string.IsNullOrWhiteSpace(this.RequiredViewModel.ErrorMessage);
        }

        /// <summary>
        /// Gets the canonical root nodes visible in the supplied filter presentation.
        /// </summary>
        /// <param name="filterPresentation">The immutable filter presentation to apply.</param>
        /// <returns>The visible root nodes in canonical order.</returns>
        private IReadOnlyList<ProjectBrowserNodeViewModel> GetVisibleRootNodes(ProjectBrowserFilterPresentation filterPresentation)
        {
            var rootNodes = this.RequiredViewModel.RootNodes;

            if (!filterPresentation.IsActive)
            {
                return rootNodes;
            }

            return rootNodes.Where(filterPresentation.IsVisible).ToArray();
        }

        /// <summary>
        /// Gets the Figma-aligned notation for a concrete model element type.
        /// </summary>
        /// <param name="elementType">The concrete model element type.</param>
        /// <returns>The element-type chip label.</returns>
        internal static string GetElementTypeLabel(Type elementType)
        {
            ArgumentNullException.ThrowIfNull(elementType);

            var presentation = ElementTypePresentation.For(elementType);
            return presentation.Stereotype ?? presentation.Kind;
        }

        /// <summary>
        /// Tracks controlled open-state changes requested by the search assistant.
        /// </summary>
        /// <param name="isOpen">Whether the search assistant should be open.</param>
        private void HandleSearchAssistantOpenChanged(bool isOpen)
        {
            if (!this.isDisposed)
            {
                this.isSearchAssistantOpen = isOpen;
            }
        }

        /// <summary>
        /// Commits one Contains criterion to the owning ViewModel.
        /// </summary>
        /// <param name="filterText">The normalized committed text.</param>
        /// <returns>A completed task.</returns>
        private Task HandleContainsCommittedAsync(string filterText)
        {
            if (!this.isDisposed)
            {
                this.RequiredViewModel.FilterText = filterText ?? string.Empty;
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Removes the committed Contains criterion from the owning ViewModel.
        /// </summary>
        /// <returns>A completed task.</returns>
        private Task HandleContainsRemovedAsync()
        {
            if (!this.isDisposed)
            {
                this.RequiredViewModel.FilterText = string.Empty;
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Toggles one selected element type through the owning ViewModel.
        /// </summary>
        /// <param name="elementType">The element type requested by the chip.</param>
        /// <returns>A completed task.</returns>
        private Task HandleElementTypeFilterToggledAsync(Type elementType)
        {
            if (!this.isDisposed)
            {
                this.RequiredViewModel.ToggleElementTypeFilter(elementType);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Clears both filter criteria through the owning ViewModel.
        /// </summary>
        /// <returns>A task representing the coherent reset.</returns>
        private Task HandleClearFilterAsync()
        {
            if (!this.isDisposed)
            {
                this.searchAssistantDraftResetVersion++;
                this.RequiredViewModel.ClearFilter();
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// Selects a node and forwards the selection without changing disclosure state.
        /// </summary>
        /// <param name="node">The selected project browser node.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        private async Task HandleNodeSelectedAsync(ProjectBrowserNodeViewModel node)
        {
            if (node == null || this.isDisposed)
            {
                return;
            }

            var viewModel = this.RequiredViewModel;

            viewModel.SelectNode(node);

            if (!node.IsGroup)
            {
                this.UrlContext?.ClearInspection();
            }

            await this.SelectedNodeChanged.InvokeAsync(node);
        }

        /// <summary>
        /// Toggles disclosure for one node without changing canonical selection.
        /// </summary>
        /// <param name="node">The node whose disclosure state is requested.</param>
        /// <returns>A completed task.</returns>
        private Task HandleNodeExpansionToggledAsync(ProjectBrowserNodeViewModel node)
        {
            if (node != null && !this.isDisposed)
            {
                this.RequiredViewModel.ToggleNode(node);
            }

            return Task.CompletedTask;
        }
    }
}
