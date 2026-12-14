// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectBrowserViewModel.cs" company="Starion Group S.A.">
// 
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
// 
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.ProjectBrowser
{
    using System.Collections.Immutable;
    using System.Collections.ObjectModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Reactive;
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using DynamicData;
    using DynamicData.Binding;

    using Mycelium.Bloom.Components.Common;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Selection;

    using ReactiveUI;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Exceptions;

    /// <summary>
    /// Provides tree, filter, and local selection state for the project browser.
    /// </summary>
    public sealed class ProjectBrowserViewModel : BloomBaseViewModel, IProjectBrowserViewModel
    {
        /// <summary>
        /// Compares derived filter presentations by their visibility semantics.
        /// </summary>
        private static readonly IEqualityComparer<ProjectBrowserFilterPresentation> FilterPresentationComparer =
            EqualityComparer<ProjectBrowserFilterPresentation>.Create(
                static (current, next) => ReferenceEquals(current, next)
                                          || (current is not null
                                              && next is not null
                                              && current.HasSameVisibilityAs(next)),
                static presentation => presentation.IsActive.GetHashCode());

        /// <summary>
        /// The model loader service used to retrieve SysML models.
        /// </summary>
        private readonly IModelLoaderService modelLoaderService;

        /// <summary>
        /// The shared element selection service.
        /// </summary>
        private readonly IElementSelectionService elementSelectionService;

        /// <summary>
        /// The model of the server project, or <see langword="null" /> when the browser shows the sample model.
        /// </summary>
        private readonly IProjectModelService projectModel;

        /// <summary>
        /// Owns the currently materialized root nodes.
        /// </summary>
        private readonly SourceList<ProjectBrowserNodeViewModel> rootNodeSource = new();

        /// <summary>
        /// Owns the distinct navigable types present in the materialized tree.
        /// </summary>
        private readonly SourceCache<Type, Type> availableElementTypeSource = new(type => type);

        /// <summary>
        /// Owns the selected element types for this project browser instance.
        /// </summary>
        private readonly SourceCache<Type, Type> selectedElementTypeSource = new(type => type);

        /// <summary>
        /// Keeps DynamicData bindings and derived-state subscriptions alive.
        /// </summary>
        private readonly CompositeDisposable subscriptions = new();

        /// <summary>
        /// Cancels initialization when final ViewModel disposal begins.
        /// </summary>
        private readonly CancellationTokenSource lifetimeCancellation = new();

        /// <summary>
        /// The stable read-only root-node projection.
        /// </summary>
        private readonly ReadOnlyObservableCollection<ProjectBrowserNodeViewModel> rootNodes;

        /// <summary>
        /// The stable read-only available-type projection.
        /// </summary>
        private readonly ReadOnlyObservableCollection<Type> availableElementTypes;

        /// <summary>
        /// The stable read-only selected-type projection.
        /// </summary>
        private readonly ReadOnlyObservableCollection<Type> selectedElementTypes;

        /// <summary>
        /// The committed Contains criterion.
        /// </summary>
        private string filterText = string.Empty;

        /// <summary>
        /// The current immutable visibility projection over the canonical tree.
        /// </summary>
        private readonly ObservableAsPropertyHelper<ProjectBrowserFilterPresentation> filterPresentation;

        /// <summary>
        /// The node selected locally in this project browser.
        /// </summary>
        [AllowNull][MaybeNull] private ProjectBrowserNodeViewModel selectedNode;

        /// <summary>
        /// The model identity waiting to be reconciled with this browser's materialized tree.
        /// </summary>
        private IElement pendingFocusElement;

        /// <summary>The row inspected only in this active Browser.</summary>
        private IProjectBrowserNodeViewModel inspectedNode;

        /// <summary>Whether workspace composition enables inspection following here.</summary>
        private bool isInspectionActive;

        /// <summary>Gets the canonical row currently inspected in this Browser, independently of local selection.</summary>
        public IProjectBrowserNodeViewModel InspectedNode
        {
            get => this.inspectedNode;
            private set => this.RaiseAndSetIfChanged(ref this.inspectedNode, value);
        }

        /// <summary>Gets or sets whether this Browser follows the shared Properties inspection.</summary>
        public bool IsInspectionActive
        {
            get => this.isInspectionActive;
            set
            {
                if (!this.IsDisposed)
                {
                    this.RaiseAndSetIfChanged(ref this.isInspectionActive, value);
                }
            }
        }

        /// <summary>
        /// Tracks whether initialization owns the current load operation.
        /// </summary>
        private int initializationState;

        /// <summary>
        /// Tracks whether final disposal has occurred.
        /// </summary>
        private int disposalState;

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectBrowserViewModel" /> class.
        /// </summary>
        /// <param name="modelLoaderService">The model loader service used to retrieve SysML models.</param>
        /// <param name="elementSelectionService">The shared element selection service.</param>
        public ProjectBrowserViewModel(IModelLoaderService modelLoaderService, IElementSelectionService elementSelectionService)
            : this(modelLoaderService, elementSelectionService, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectBrowserViewModel" /> class that shows the server project when one
        /// is configured, and follows its changes.
        /// </summary>
        /// <param name="modelLoaderService">The model loader service used to retrieve SysML models.</param>
        /// <param name="elementSelectionService">The shared element selection service.</param>
        /// <param name="projectModel">The model of the server project, or <see langword="null" /> to show the sample model only.</param>
        public ProjectBrowserViewModel(IModelLoaderService modelLoaderService, IElementSelectionService elementSelectionService, IProjectModelService projectModel)
        {
            ArgumentNullException.ThrowIfNull(modelLoaderService);
            ArgumentNullException.ThrowIfNull(elementSelectionService);

            this.modelLoaderService = modelLoaderService;
            this.elementSelectionService = elementSelectionService;
            this.projectModel = projectModel is { IsServerProject: true } ? projectModel : null;

            if (this.projectModel is not null)
            {
                this.subscriptions.Add(System.ObservableExtensions.Subscribe(this.projectModel.ModelChanged, this.RebuildTree));
            }

            this.subscriptions.Add(System.ObservableExtensions.Subscribe(
                this.availableElementTypeSource
                    .Connect()
                    .SortAndBind(out var boundAvailableElementTypes, SortExpressionComparer<Type>.Ascending(type => type.Name))));
            this.availableElementTypes = boundAvailableElementTypes;

            this.subscriptions.Add(System.ObservableExtensions.Subscribe(
                this.selectedElementTypeSource
                    .Connect()
                    .SortAndBind(out var boundSelectedElementTypes, SortExpressionComparer<Type>.Ascending(type => type.Name))));
            this.selectedElementTypes = boundSelectedElementTypes;

            this.filterPresentation = Observable.CombineLatest(
                    this.WhenAnyValue(viewModel => viewModel.FilterText),
                    this.rootNodeSource
                        .Connect()
                        .ToCollection()
                        .StartWith(Array.Empty<ProjectBrowserNodeViewModel>()),
                    this.selectedElementTypeSource
                        .Connect()
                        .ToCollection()
                        .StartWith(Array.Empty<Type>()),
                    CreateFilterPresentation)
                .DistinctUntilChanged(FilterPresentationComparer)
                .ToProperty(this, viewModel => viewModel.FilterPresentation, ProjectBrowserFilterPresentation.Inactive);
            this.subscriptions.Add(this.filterPresentation);

            this.subscriptions.Add(System.ObservableExtensions.Subscribe(this.rootNodeSource.Connect().Bind(out var boundRootNodes)));
            this.rootNodes = boundRootNodes;

            this.subscriptions.Add(System.ObservableExtensions.Subscribe(
                Observable.CombineLatest(
                        this.WhenAnyValue(viewModel => viewModel.PendingFocusElement),
                        this.rootNodeSource
                            .Connect()
                            .ToCollection()
                            .StartWith(Array.Empty<ProjectBrowserNodeViewModel>()),
                        CreateFocusPath)
                    .Where(path => path.Count > 0),
                this.ApplyFocusPath));

            this.subscriptions.Add(Observable.Merge(
                    this.elementSelectionService.WhenAnyValue(context => context.InspectedElement, context => context.SelectedElement).Select(_ => Unit.Default),
                    this.WhenAnyValue(browser => browser.FilterPresentation, browser => browser.IsInspectionActive).Select(_ => Unit.Default),
                    this.rootNodeSource.Connect().Select(_ => Unit.Default))
                .Subscribe(_ => this.UpdateInspectionFocus()));
        }

        /// <summary>
        /// Gets the root nodes displayed by the project browser.
        /// </summary>
        public ReadOnlyObservableCollection<ProjectBrowserNodeViewModel> RootNodes => this.rootNodes;

        /// <summary>
        /// Gets the distinct element types available in the currently loaded model.
        /// </summary>
        public ReadOnlyObservableCollection<Type> AvailableElementTypes => this.availableElementTypes;

        /// <summary>
        /// Gets or sets the committed Contains criterion.
        /// </summary>
        public string FilterText
        {
            get => this.filterText;
            set
            {
                if (!this.IsDisposed)
                {
                    this.RaiseAndSetIfChanged(ref this.filterText, value ?? string.Empty);
                }
            }
        }

        /// <summary>
        /// Gets the element types selected for filtering in this project browser.
        /// </summary>
        public ReadOnlyObservableCollection<Type> SelectedElementTypes => this.selectedElementTypes;

        /// <summary>
        /// Gets the current immutable visibility projection over the canonical tree.
        /// </summary>
        public ProjectBrowserFilterPresentation FilterPresentation => this.filterPresentation.Value;

        /// <summary>
        /// Gets the node selected locally in this project browser.
        /// </summary>
        [AllowNull]
        [MaybeNull]
        public ProjectBrowserNodeViewModel SelectedNode
        {
            get => this.selectedNode;
            private set => this.RaiseAndSetIfChanged(ref this.selectedNode, value);
        }

        /// <summary>
        /// Gets or sets model identity pending local tree-focus reconciliation.
        /// </summary>
        private IElement PendingFocusElement
        {
            get => this.pendingFocusElement;
            set => this.RaiseAndSetIfChanged(ref this.pendingFocusElement, value);
        }

        /// <summary>
        /// Initializes the project browser from the Quantities model.
        /// </summary>
        /// <param name="cancellationToken">Cancels initialization.</param>
        /// <returns><see langword="true" /> when a new tree is loaded; otherwise, <see langword="false" />.</returns>
        public async Task<bool> InitializeAsync(CancellationToken cancellationToken)
        {
            if (this.IsDisposed
                || cancellationToken.IsCancellationRequested
                || this.IsLoaded
                || Interlocked.CompareExchange(ref this.initializationState, 1, 0) != 0)
            {
                return false;
            }

            using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.lifetimeCancellation.Token);
            var initializationToken = linkedCancellation.Token;
            this.StartLoading();

            try
            {
                var model = this.projectModel is null
                    ? await Task.Run(this.modelLoaderService.LoadQuantitiesModel, CancellationToken.None).WaitAsync(initializationToken)
                    : await Task.Run(() => this.projectModel.LoadAsync(initializationToken), CancellationToken.None).WaitAsync(initializationToken);

                initializationToken.ThrowIfCancellationRequested();

                if (model is null)
                {
                    this.HandleInitializationError("The Quantities model is unavailable.");

                    return false;
                }

                var stagedNodeIds = new HashSet<string>(StringComparer.Ordinal);
                var stagedAvailableElementTypes = new HashSet<Type>();
                var builder = new StagedTreeBuilder(stagedNodeIds, stagedAvailableElementTypes, initializationToken);
                var rootNode = builder.BuildNode(model, "root", isModelRoot: true);

                initializationToken.ThrowIfCancellationRequested();

                return this.TryPublishTree(rootNode, stagedAvailableElementTypes, initializationToken);
            }
            catch (Exception) when (initializationToken.IsCancellationRequested || this.IsDisposed)
            {
                return false;
            }
            catch (Exception exception)
            {
                this.HandleInitializationError(exception.Message);

                return false;
            }
            finally
            {
                Interlocked.Exchange(ref this.initializationState, 0);

                if (!this.IsDisposed)
                {
                    this.StopLoading();
                }
            }
        }

        /// <summary>
        /// Toggles an expandable node while filtering is inactive.
        /// </summary>
        /// <param name="node">The node to expand or collapse.</param>
        public void ToggleNode(ProjectBrowserNodeViewModel node)
        {
            ArgumentNullException.ThrowIfNull(node);

            if (!this.IsDisposed && !this.FilterPresentation.IsActive && node.HasChildren)
            {
                node.IsExpanded = !node.IsExpanded;
            }
        }

        /// <summary>
        /// Clears the committed text and selected type criteria.
        /// </summary>
        public void ClearFilter()
        {
            if (this.IsDisposed)
            {
                return;
            }

            this.FilterText = string.Empty;
            this.selectedElementTypeSource.Clear();
        }

        /// <summary>
        /// Adds or removes an available runtime model type from the active filter.
        /// </summary>
        /// <param name="elementType">The runtime model element type to toggle.</param>
        public void ToggleElementTypeFilter(Type elementType)
        {
            ArgumentNullException.ThrowIfNull(elementType);

            if (this.IsDisposed)
            {
                return;
            }

            if (!this.availableElementTypeSource.Lookup(elementType).HasValue)
            {
                throw new ArgumentOutOfRangeException(nameof(elementType), elementType, "The element type must be available in the navigable tree.");
            }

            if (this.selectedElementTypeSource.Lookup(elementType).HasValue)
            {
                this.selectedElementTypeSource.RemoveKey(elementType);
            }
            else
            {
                this.selectedElementTypeSource.AddOrUpdate(elementType);
            }
        }

        /// <summary>
        /// Selects a local project browser node and updates the shared details context.
        /// </summary>
        /// <param name="node">The node to select.</param>
        public void SelectNode(ProjectBrowserNodeViewModel node)
        {
            ArgumentNullException.ThrowIfNull(node);

            if (!this.IsDisposed && node.IsGroup)
            {
                this.ToggleNode(node);
            }
            else if (!this.IsDisposed)
            {
                this.SelectedNode = node;
                this.elementSelectionService.SelectedElement = node.SourceElement;
                this.elementSelectionService.InspectedElement = null;
            }
        }

        /// <summary>
        /// Queues a canonical model identity for local focus once its browser path is available.
        /// </summary>
        /// <param name="element">The canonical model element to focus.</param>
        public void FocusElement(IElement element)
        {
            ArgumentNullException.ThrowIfNull(element);

            if (!this.IsDisposed)
            {
                this.PendingFocusElement = element;
            }
        }

        /// <summary>
        /// Cancels loading and releases the reactive collections owned by this ViewModel.
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref this.disposalState, 1) != 0)
            {
                return;
            }

            this.lifetimeCancellation.Cancel();
            this.subscriptions.Dispose();
            this.selectedElementTypeSource.Dispose();
            this.availableElementTypeSource.Dispose();
            this.rootNodeSource.Dispose();
            this.lifetimeCancellation.Dispose();
        }

        /// <summary>Reveals only an existing, visible canonical row, without invoking selection or clearing filters.</summary>
        private void UpdateInspectionFocus()
        {
            if (this.IsDisposed)
            {
                return;
            }

            var element = this.elementSelectionService.InspectedElement;
            var selectedId = this.elementSelectionService.SelectedElement?.ElementId;
            var path = this.IsInspectionActive && element is not null
                       && !(ReferenceEquals(element, this.elementSelectionService.SelectedElement)
                            || (!string.IsNullOrWhiteSpace(element.ElementId) && string.Equals(element.ElementId, selectedId, StringComparison.Ordinal)))
                ? CreateFocusPath(element, this.RootNodes)
                : Array.Empty<ProjectBrowserNodeViewModel>();
            var target = path.Count == 0 ? null : path[^1];
            if (target is null || !ReferenceEquals(target.SourceElement, element)
                || !this.FilterPresentation.IsVisible(target))
            {
                this.InspectedNode = null;
                return;
            }

            if (!this.FilterPresentation.IsActive)
            {
                foreach (var ancestor in path.Take(path.Count - 1))
                {
                    ancestor.IsExpanded = true;
                }
            }

            this.InspectedNode = target;
        }

        /// <summary>
        /// Gets a value indicating whether final disposal has occurred.
        /// </summary>
        private bool IsDisposed => Volatile.Read(ref this.disposalState) != 0;

        /// <summary>
        /// Locates the exact node and ancestor path for one pending model identity.
        /// </summary>
        /// <param name="element">The canonical model element awaiting focus.</param>
        /// <param name="rootNodes">The currently materialized canonical roots.</param>
        /// <returns>The ancestor path ending at the target node, or an empty path while unresolved.</returns>
        private static IReadOnlyList<ProjectBrowserNodeViewModel> CreateFocusPath(IElement element, IReadOnlyCollection<ProjectBrowserNodeViewModel> rootNodes)
        {
            if (element is null)
            {
                return [];
            }

            return rootNodes
                       .Select(rootNode => rootNode.FindPathTo(element))
                       .FirstOrDefault(path => path.Count > 0)
                   ?? [];
        }

        /// <summary>
        /// Applies one resolved local focus path without changing shared application selection.
        /// </summary>
        /// <param name="path">The ancestor path ending at the local target node.</param>
        private void ApplyFocusPath(IReadOnlyList<ProjectBrowserNodeViewModel> path)
        {
            if (this.IsDisposed || path.Count == 0)
            {
                return;
            }

            for (var index = 0; index < path.Count - 1; index++)
            {
                path[index].IsExpanded = true;
            }

            this.SelectedNode = path[^1];
            this.PendingFocusElement = null;
        }

        /// <summary>
        /// Publishes a fully staged tree and its available filter types.
        /// </summary>
        /// <param name="rootNode">The staged root node.</param>
        /// <param name="stagedElementTypes">The staged distinct navigable types.</param>
        /// <param name="cancellationToken">Cancels publication before staged state is exposed.</param>
        /// <returns><see langword="true" /> when the staged tree was published; otherwise, <see langword="false" />.</returns>
        private bool TryPublishTree(ProjectBrowserNodeViewModel rootNode, IReadOnlyCollection<Type> stagedElementTypes, CancellationToken cancellationToken)
        {
            if (this.IsDisposed || cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            this.SelectedNode = rootNode;
            rootNode.IsExpanded = rootNode.HasChildren;

            this.availableElementTypeSource.Edit(types =>
            {
                types.Clear();
                types.AddOrUpdate(stagedElementTypes);
            });

            this.rootNodeSource.Edit(nodes =>
            {
                nodes.Clear();
                nodes.Add(rootNode);
            });

            this.SetLoaded();

            return true;
        }

        /// <summary>
        /// Rebuilds the tree from the updated model, keeping the open nodes, the selected node and the type filter.
        /// </summary>
        /// <param name="model">The root namespace of the updated model.</param>
        private void RebuildTree(INamespace model)
        {
            if (this.IsDisposed || !this.IsLoaded || model is null)
            {
                return;
            }

            var expandedIds = new HashSet<string>(StringComparer.Ordinal);
            CollectExpandedIds(this.RootNodes, expandedIds);
            var selectedId = this.SelectedNode?.Id;

            try
            {
                var stagedElementTypes = new HashSet<Type>();
                var builder = new StagedTreeBuilder(new HashSet<string>(StringComparer.Ordinal), stagedElementTypes, this.lifetimeCancellation.Token);
                var rootNode = builder.BuildNode(model, "root", isModelRoot: true);
                RestoreExpandedIds(rootNode, expandedIds);

                this.availableElementTypeSource.Edit(types =>
                {
                    types.Clear();
                    types.AddOrUpdate(stagedElementTypes);
                });

                this.selectedElementTypeSource.Edit(types => types.RemoveKeys([.. types.Keys.Where(type => !stagedElementTypes.Contains(type))]));

                this.rootNodeSource.Edit(nodes =>
                {
                    nodes.Clear();
                    nodes.Add(rootNode);
                });

                this.SelectedNode = FindNode(rootNode, selectedId) ?? rootNode;
            }
            catch (OperationCanceledException) when (this.IsDisposed)
            {
                // The browser has closed during the rebuild.
            }
            catch (Exception exception) when (!this.IsDisposed)
            {
                this.HandleInitializationError(exception.Message);
            }
        }

        /// <summary>
        /// Collects the identifiers of the open nodes of a tree.
        /// </summary>
        /// <param name="nodes">The nodes to look into.</param>
        /// <param name="expandedIds">The identifiers of the open nodes.</param>
        private static void CollectExpandedIds(IEnumerable<ProjectBrowserNodeViewModel> nodes, HashSet<string> expandedIds)
        {
            foreach (var node in nodes)
            {
                if (node.IsExpanded)
                {
                    expandedIds.Add(node.Id);
                }

                CollectExpandedIds(node.Children, expandedIds);
            }
        }

        /// <summary>
        /// Opens again the nodes of a rebuilt tree that were open before.
        /// </summary>
        /// <param name="node">The node to restore, with its children.</param>
        /// <param name="expandedIds">The identifiers of the nodes that were open.</param>
        private static void RestoreExpandedIds(ProjectBrowserNodeViewModel node, HashSet<string> expandedIds)
        {
            node.IsExpanded = node.HasChildren && expandedIds.Contains(node.Id);

            foreach (var child in node.Children)
            {
                RestoreExpandedIds(child, expandedIds);
            }
        }

        /// <summary>
        /// Finds a node of a tree by its identifier.
        /// </summary>
        /// <param name="node">The node to look into, with its children.</param>
        /// <param name="nodeId">The identifier of the node, or <see langword="null" />.</param>
        /// <returns>The node, or <see langword="null" /> when the tree has none with that identifier.</returns>
        private static ProjectBrowserNodeViewModel FindNode(ProjectBrowserNodeViewModel node, string nodeId)
        {
            if (nodeId is null)
            {
                return null;
            }

            return string.Equals(node.Id, nodeId, StringComparison.Ordinal)
                ? node
                : node.Children.Select(child => FindNode(child, nodeId)).FirstOrDefault(found => found is not null);
        }

        /// <summary>
        /// Clears the materialized tree after an initialization failure.
        /// </summary>
        private void ResetTree()
        {
            if (this.IsDisposed)
            {
                return;
            }

            this.SelectedNode = null;
            this.rootNodeSource.Clear();
            this.availableElementTypeSource.Clear();
            this.selectedElementTypeSource.Clear();
        }

        /// <summary>
        /// Resets materialized state and exposes an initialization failure.
        /// </summary>
        /// <param name="errorMessage">The initialization failure message.</param>
        private void HandleInitializationError(string errorMessage)
        {
            if (this.IsDisposed)
            {
                return;
            }

            this.ResetTree();
            this.SetError(errorMessage);
        }

        /// <summary>
        /// Creates a visibility projection from the current roots and criteria.
        /// </summary>
        /// <param name="filterText">The entered text criterion.</param>
        /// <param name="rootNodes">The canonical root nodes.</param>
        /// <param name="selectedElementTypes">The selected concrete element types.</param>
        /// <returns>The immutable visibility presentation.</returns>
        private static ProjectBrowserFilterPresentation CreateFilterPresentation(
            string filterText,
            IReadOnlyCollection<ProjectBrowserNodeViewModel> rootNodes,
            IReadOnlyCollection<Type> selectedElementTypes)
        {
            var matchingText = (filterText ?? string.Empty).Trim();

            if (matchingText.Length == 0 && selectedElementTypes.Count == 0)
            {
                return ProjectBrowserFilterPresentation.Inactive;
            }

            var visibleNodes = ImmutableHashSet.CreateBuilder<ProjectBrowserNodeViewModel>(ReferenceEqualityComparer.Instance);

            foreach (var rootNode in rootNodes)
            {
                IncludeVisibleNode(rootNode, matchingText, selectedElementTypes, visibleNodes, ancestorDisplayNameMatches: false);
            }

            return ProjectBrowserFilterPresentation.CreateActive(visibleNodes);
        }

        /// <summary>
        /// Adds a matching node and its ancestor chain to a visibility projection.
        /// </summary>
        /// <param name="node">The canonical node being evaluated.</param>
        /// <param name="matchingText">The trimmed text criterion.</param>
        /// <param name="selectedElementTypes">The selected concrete element types.</param>
        /// <param name="visibleNodes">The reference-identity visibility builder.</param>
        /// <param name="ancestorDisplayNameMatches">
        /// Whether an ancestor's display name already matches the text criterion.
        /// </param>
        /// <returns>Whether the node directly matches or owns a visible descendant.</returns>
        private static bool IncludeVisibleNode(
            ProjectBrowserNodeViewModel node,
            string matchingText,
            IReadOnlyCollection<Type> selectedElementTypes,
            ImmutableHashSet<ProjectBrowserNodeViewModel>.Builder visibleNodes,
            bool ancestorDisplayNameMatches)
        {
            var displayNameMatches = !node.IsGroup && ContainsText(node.DisplayName, matchingText);
            var hasVisibleDescendant = false;

            foreach (var childNode in node.Children)
            {
                hasVisibleDescendant |= IncludeVisibleNode(childNode, matchingText, selectedElementTypes, visibleNodes, ancestorDisplayNameMatches || displayNameMatches);
            }

            if (!hasVisibleDescendant
                && !DirectlyMatches(node, matchingText, selectedElementTypes, displayNameMatches, ancestorDisplayNameMatches))
            {
                return false;
            }

            visibleNodes.Add(node);

            return true;
        }

        /// <summary>
        /// Determines whether a node satisfies every active criterion.
        /// </summary>
        /// <param name="node">The canonical node.</param>
        /// <param name="matchingText">The trimmed text criterion.</param>
        /// <param name="selectedElementTypes">The selected concrete element types.</param>
        /// <param name="displayNameMatches">Whether the node's display name matches the text criterion.</param>
        /// <param name="ancestorDisplayNameMatches">
        /// Whether an ancestor's display name already matches the text criterion.
        /// </param>
        /// <returns>Whether every active criterion matches the node.</returns>
        private static bool DirectlyMatches(
            ProjectBrowserNodeViewModel node,
            string matchingText,
            IReadOnlyCollection<Type> selectedElementTypes,
            bool displayNameMatches,
            bool ancestorDisplayNameMatches)
        {
            var textMatches = matchingText.Length == 0
                              || displayNameMatches
                              || (!ancestorDisplayNameMatches
                                  && ContainsText(node.QualifiedName, matchingText));

            return !node.IsGroup && textMatches
                   && (selectedElementTypes.Count == 0 || selectedElementTypes.Contains(node.ElementType));
        }

        /// <summary>
        /// Determines whether source text contains a non-empty criterion using ordinal-ignore-case comparison.
        /// </summary>
        /// <param name="source">The source text.</param>
        /// <param name="matchingText">The trimmed text criterion.</param>
        /// <returns>Whether the criterion occurs in the source text.</returns>
        private static bool ContainsText(string source, string matchingText)
        {
            return matchingText.Length > 0
                   && source?.Contains(matchingText, StringComparison.OrdinalIgnoreCase) == true;
        }

        /// <summary>
        /// Owns mutable staging state for one construction, never published until the build succeeds.
        /// </summary>
        private sealed class StagedTreeBuilder
        {
            /// <summary>
            /// The identifiers assigned during this build.
            /// </summary>
            private readonly HashSet<string> stagedNodeIds;

            /// <summary>
            /// The distinct navigable types encountered during this build.
            /// </summary>
            private readonly HashSet<Type> stagedElementTypes;

            /// <summary>
            /// Cancels construction without exposing partially built nodes.
            /// </summary>
            private readonly CancellationToken cancellationToken;

            /// <summary>
            /// Creates a builder confined to one initialization attempt.
            /// </summary>
            /// <param name="stagedNodeIds">The build's unique occurrence identifiers.</param>
            /// <param name="stagedElementTypes">The build's available filter types.</param>
            /// <param name="cancellationToken">The initialization and lifetime cancellation token.</param>
            public StagedTreeBuilder(HashSet<string> stagedNodeIds, HashSet<Type> stagedElementTypes, CancellationToken cancellationToken)
            {
                this.stagedNodeIds = stagedNodeIds;
                this.stagedElementTypes = stagedElementTypes;
                this.cancellationToken = cancellationToken;
            }

            /// <summary>
            /// Builds a project browser node without mutating published state.
            /// </summary>
            /// <param name="element">The SysML element represented by the node.</param>
            /// <param name="fallbackId">The fallback identifier used when the element has no identifier.</param>
            /// <param name="isModelRoot">Whether the element is the authoritative loaded model root.</param>
            /// <param name="membership">The membership describing this particular occurrence.</param>
            /// <param name="ancestors">The canonical identities on this occurrence's path, to stop reference cycles.</param>
            /// <param name="isImported">Whether the SDK identifies this occurrence as an imported membership.</param>
            /// <param name="importingNamespace">The namespace defining effective import visibility.</param>
            /// <returns>The project browser node for the provided SysML element.</returns>
            public ProjectBrowserNodeViewModel BuildNode(
                IElement element,
                string fallbackId,
                bool isModelRoot = false,
                IMembership membership = null,
                HashSet<IElement> ancestors = null,
                bool isImported = false,
                INamespace importingNamespace = null)
            {
                this.cancellationToken.ThrowIfCancellationRequested();

                var elementType = element.GetType();

                this.stagedElementTypes.Add(elementType);

                var elementId = element.ElementId.ToDisplayString();
                var nodeId = CreateUniqueNodeId(this.stagedNodeIds, string.IsNullOrWhiteSpace(elementId) ? fallbackId : elementId);
                var hiddenElements = new List<IElement>();
                var path = new HashSet<IElement>(ancestors ?? [], ReferenceEqualityComparer.Instance);
                var children = path.Add(element) ? this.BuildChildren(element, nodeId, hiddenElements, path) : [];
                string qualifiedName;

                try
                {
                    qualifiedName = element.qualifiedName.ToDisplayString();
                }
                catch (IncompleteModelException)
                {
                    qualifiedName = string.Empty;
                }

                var displayName = ProjectBrowserElementProjection.GetDisplayName(element, isModelRoot, out var uiDisplayLabel);

                if (membership is not IOwningMembership && !string.IsNullOrWhiteSpace(membership?.MemberName))
                {
                    displayName = membership.MemberName;
                }

                var metadata = new ProjectBrowserNodeMetadata(elementId, qualifiedName, element, hiddenElements, isModelRoot, uiDisplayLabel);

                return new ProjectBrowserNodeViewModel(nodeId, displayName, metadata, children, membership, isImported, importingNamespace);
            }

            /// <summary>
            /// Reads resolved imported memberships without inventing targets for incomplete imports.
            /// </summary>
            /// <param name="modelNamespace">The namespace supplying imported member occurrences.</param>
            /// <returns>The SDK's resolved imported memberships, or an empty set if unresolved.</returns>
            private static IReadOnlyList<IMembership> GetImportedMemberships(INamespace modelNamespace)
            {
                try
                {
                    return modelNamespace.importedMembership ?? [];
                }
                catch (IncompleteModelException)
                {
                    return [];
                }
            }

            /// <summary>
            /// Associates an excluded subtree and its relationships with its canonical visible owner.
            /// </summary>
            /// <param name="element">The root of the excluded subtree.</param>
            /// <param name="hiddenElements">The owner's hidden navigation identities.</param>
            private static void AddOwnedDescendants(IElement element, ICollection<IElement> hiddenElements)
            {
                foreach (var relationship in element.OwnedRelationship ?? [])
                {
                    hiddenElements.Add(relationship);
                }

                foreach (var child in element.ownedElement ?? [])
                {
                    if (child == null)
                    {
                        continue;
                    }

                    hiddenElements.Add(child);
                    AddOwnedDescendants(child, hiddenElements);
                }
            }

            /// <summary>
            /// Creates an identifier that is unique within the staged tree.
            /// </summary>
            /// <param name="stagedNodeIds">The identifiers already assigned.</param>
            /// <param name="preferredId">The preferred node identifier.</param>
            /// <returns>A unique project browser node identifier.</returns>
            private static string CreateUniqueNodeId(HashSet<string> stagedNodeIds, string preferredId)
            {
                if (stagedNodeIds.Add(preferredId))
                {
                    return preferredId;
                }

                var suffix = 2;
                var candidateId = string.Create(CultureInfo.InvariantCulture, $"{preferredId}-{suffix}");

                while (!stagedNodeIds.Add(candidateId))
                {
                    suffix++;
                    candidateId = string.Create(CultureInfo.InvariantCulture, $"{preferredId}-{suffix}");
                }

                return candidateId;
            }

            /// <summary>
            /// Traverses owned occurrences before imports and groups once at the visible owner.
            /// </summary>
            /// <param name="element">The owner or transparent membership being traversed.</param>
            /// <param name="parentNodeId">The parent occurrence identifier.</param>
            /// <param name="hiddenElements">The visible owner's hidden navigation identities.</param>
            /// <param name="ancestors">Canonical identities on this occurrence's path.</param>
            /// <param name="membership">The transparent membership for this occurrence.</param>
            /// <returns>The ordered children, grouped only for a visible owner.</returns>
            private List<ProjectBrowserNodeViewModel> BuildChildren(
                IElement element,
                string parentNodeId,
                List<IElement> hiddenElements,
                HashSet<IElement> ancestors,
                IMembership membership = null)
            {
                var children = new List<ProjectBrowserNodeViewModel>();
                hiddenElements.AddRange(element.OwnedRelationship?
                    .Where(relationship => relationship != null
                                           && !ProjectBrowserElementProjection.IsNavigable(relationship)) ?? []);

                var index = this.AddOwnedChildren(element, parentNodeId, hiddenElements, ancestors, membership, children);

                if (element is INamespace modelNamespace)
                {
                    this.AddImportedChildren(modelNamespace, parentNodeId, hiddenElements, ancestors, children, index);
                }

                // Group once at the visible owner, after traversing transparent memberships.
                return element is IMembership ? children : this.GroupChildren(children, parentNodeId);
            }

            /// <summary>
            /// Enumerates owned elements, aliases and a transparent membership's referenced target in SDK order.
            /// </summary>
            /// <param name="element">The owner or membership being traversed.</param>
            /// <param name="membership">The transparent membership for this occurrence.</param>
            /// <returns>The owned occurrences without collapsing repeated canonical identities.</returns>
            private static IEnumerable<IElement> GetOwnedOccurrences(IElement element, IMembership membership)
            {
                var ownedElements = element.ownedElement ?? [];
                var occurrences = ownedElements.Concat(element.OwnedRelationship?
                    .OfType<IMembership>().Where(candidate => candidate is not IOwningMembership
                        && candidate.MemberElement != null && !ownedElements.Contains(candidate)) ?? []);

                if (element is IMembership and not IOwningMembership && membership?.MemberElement is { } member
                    && !ownedElements.Contains(member))
                {
                    occurrences = occurrences.Append(member);
                }

                return occurrences;
            }

            /// <summary>
            /// Builds owned occurrences and associates excluded structure with the visible owner.
            /// </summary>
            /// <param name="element">The owner or transparent membership being traversed.</param>
            /// <param name="parentNodeId">The parent occurrence identifier.</param>
            /// <param name="hiddenElements">The visible owner's hidden navigation identities.</param>
            /// <param name="ancestors">Canonical identities on this occurrence's path.</param>
            /// <param name="membership">The transparent membership for this occurrence.</param>
            /// <param name="children">The ordered children being assembled.</param>
            /// <returns>The next fallback index, including null and excluded owned occurrences.</returns>
            private int AddOwnedChildren(
                IElement element,
                string parentNodeId,
                List<IElement> hiddenElements,
                HashSet<IElement> ancestors,
                IMembership membership,
                List<ProjectBrowserNodeViewModel> children)
            {
                var index = 0;

                foreach (var childElement in GetOwnedOccurrences(element, membership))
                {
                    this.cancellationToken.ThrowIfCancellationRequested();

                    if (childElement != null)
                    {
                        var childId = string.Create(CultureInfo.InvariantCulture, $"{parentNodeId}/{index}");

                        var occurrenceMembership = element as IMembership ?? membership ?? childElement.owningMembership;

                        if (ProjectBrowserElementProjection.IsExcluded(childElement, occurrenceMembership))
                        {
                            hiddenElements.Add(childElement);
                            AddOwnedDescendants(childElement, hiddenElements);
                        }
                        else if (ProjectBrowserElementProjection.IsElidedMembership(childElement))
                        {
                            hiddenElements.Add(childElement);
                            children.AddRange(this.BuildChildren(childElement, childId, hiddenElements, ancestors, childElement as IMembership));
                        }
                        else
                        {
                            children.Add(this.BuildNode(childElement, childId, membership: occurrenceMembership, ancestors: ancestors));
                        }
                    }

                    index++;
                }

                return index;
            }

            /// <summary>
            /// Appends resolved imported occurrences with their effective namespace visibility.
            /// </summary>
            /// <param name="modelNamespace">The namespace supplying imported memberships.</param>
            /// <param name="parentNodeId">The parent occurrence identifier.</param>
            /// <param name="hiddenElements">The visible owner's hidden navigation identities.</param>
            /// <param name="ancestors">Canonical identities on this occurrence's path.</param>
            /// <param name="children">The ordered children being assembled.</param>
            /// <param name="index">The next fallback index after owned traversal.</param>
            private void AddImportedChildren(
                INamespace modelNamespace,
                string parentNodeId,
                List<IElement> hiddenElements,
                HashSet<IElement> ancestors,
                List<ProjectBrowserNodeViewModel> children,
                int index)
            {
                foreach (var imported in GetImportedMemberships(modelNamespace))
                {
                    this.cancellationToken.ThrowIfCancellationRequested();
                    var importedElement = imported.MemberElement;

                    if (importedElement == null || modelNamespace.OwnedRelationship?.Contains(imported) == true)
                    {
                        continue;
                    }

                    if (ProjectBrowserElementProjection.IsExcluded(importedElement, imported))
                    {
                        hiddenElements.Add(imported);
                        hiddenElements.Add(importedElement);
                        AddOwnedDescendants(importedElement, hiddenElements);
                        continue;
                    }

                    var childId = $"{parentNodeId}/import/{index++}";
                    children.Add(this.BuildNode(importedElement, childId, membership: imported, ancestors: ancestors, isImported: true, importingNamespace: modelNamespace));
                }
            }

            /// <summary>
            /// Places structural children first, then synthetic groups in first-occurrence order.
            /// </summary>
            /// <param name="children">The owned and imported children in traversal order.</param>
            /// <param name="parentNodeId">The visible owner's occurrence identifier.</param>
            /// <returns>The ordered structural rows and groups.</returns>
            private List<ProjectBrowserNodeViewModel> GroupChildren(List<ProjectBrowserNodeViewModel> children, string parentNodeId)
            {
                var result = children.Where(child => child.Group == null).ToList();

                foreach (var group in children.Where(child => child.Group != null).GroupBy(child => child.Group))
                {
                    var groupId = CreateUniqueNodeId(this.stagedNodeIds, $"{parentNodeId}/group/{group.Key}");
                    result.Add(new ProjectBrowserNodeViewModel(groupId, group.Key, group.ToArray()));
                }

                return result;
            }
        }
    }
}
