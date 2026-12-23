// ------------------------------------------------------------------------------------------------
// <copyright file="Modelling.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Pages.Workspace
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;
    using System.Reactive.Threading.Tasks;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.Bloom.ViewModel.WorkspaceEditor;

    using ReactiveUI;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Composes the routed engineering editor and owns its feature-specific ViewModels.
    /// </summary>
    public sealed partial class Modelling : ComponentBase, IDisposable
    {
        /// <summary>
        /// The number of editor groups represented by the native desktop design when configuration permits it.
        /// </summary>
        private const int DefaultEditorGroupCount = 3;

        /// <summary>
        /// The composition-owned action that opens independent Project Browser content.
        /// </summary>
        private const string ProjectBrowserActionId = "open-project-browser";

        /// <summary>
        /// The composition-owned key used by the Project Browser editor.
        /// </summary>
        private const string ProjectBrowserViewTypeKey = "project-browser";

        /// <summary>
        /// The rendering-neutral key used by structural editor placeholders.
        /// </summary>
        private const string PlaceholderViewTypeKey = "placeholder";

        /// <summary>
        /// The Figma-derived relative weights for the default three-group composition.
        /// </summary>
        private static readonly double[] DefaultEditorGroupWeights = [300d, 320d, 868d];

        /// <summary>
        /// The composition-owned presentation metadata for editor kinds available in this workspace.
        /// </summary>
        private static readonly EditorTypePresentation[] EditorTypes =
        [
            new(ProjectBrowserActionId, "Project Browser", ProjectBrowserViewTypeKey, SymbolIconName.Tree)
        ];

        /// <summary>
        /// Owns URL-restoration observation for this routed page instance.
        /// </summary>
        private readonly CompositeDisposable subscriptions = new();

        /// <summary>
        /// The cancellation of an opening of the project that is still running when the page is removed.
        /// </summary>
        private readonly CancellationTokenSource closing = new();

        /// <summary>
        /// The Project Browser ViewModels owned by their exact durable editor-tab identities.
        /// </summary>
        private readonly Dictionary<Guid, IProjectBrowserViewModel> projectBrowserViewModels = [];

        /// <summary>The session state owned by each exact diagram editor tab.</summary>
        private readonly Dictionary<Guid, DiagramEditorSession> diagrams = [];

        /// <summary>
        /// The initial-only presentation weights supplied to the editor workspace.
        /// </summary>
        private IReadOnlyDictionary<Guid, double> initialGroupWeights = new Dictionary<Guid, double>();

        /// <summary>
        /// A value indicating whether final component disposal has occurred.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// The number assigned to the next generic placeholder tab.
        /// </summary>
        private int nextPlaceholderTabNumber;

        /// <summary>Gets or sets the registered editor actions and caller-owned factories.</summary>
        [Inject]
        private DiagramEditorRegistry DiagramEditors { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates editor state owned by this routed page.
        /// </summary>
        [Inject]
        private Func<IWorkspaceEditorViewModel> WorkspaceEditorViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates Project Browser state owned by an editor tab.
        /// </summary>
        [Inject]
        private Func<IProjectBrowserViewModel> ProjectBrowserViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the logger used for renderer-bound focus failures.
        /// </summary>
        [Inject]
        private ILogger<Modelling> Logger { get; set; }

        /// <summary>
        /// Gets or sets the project opened in the workspace, which this page opens from its address and the header names.
        /// </summary>
        [Inject]
        private IWorkspaceProjectViewModel ProjectViewModel { get; set; }

        /// <summary>
        /// Gets or sets the navigation manager that leaves for the start, not found or error page.
        /// </summary>
        [Inject]
        private NavigationManager NavigationManager { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the project named by the address, kept as text so that the ViewModel decides on a
        /// malformed one.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.ProjectParameter)]
        public string Project { get; set; }

        /// <summary>
        /// Gets or sets the slug of the organization the project was opened from, named by the address.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.OrganizationParameter)]
        public string Organization { get; set; }

        /// <summary>
        /// Gets or sets the layout-owned URL context when rendered in the workspace route hierarchy.
        /// </summary>
        [CascadingParameter]
        private IWorkspaceUrlContextService UrlContextService { get; set; }

        /// <summary>Gets or sets the layout-owned reveal intent without transferring selection state.</summary>
        [CascadingParameter(Name = "PropertiesRequested")]
        private EventCallback PropertiesRequested { get; set; }

        /// <summary>Gets or sets the layout's local Browser reveal registration callback.</summary>
        [CascadingParameter(Name = "RegisterBrowserReveal")]
        private Action<object, EventCallback<SysML2.NET.Core.POCO.Root.Elements.IElement>> RegisterBrowserReveal { get; set; }

        /// <summary>Tracks whether this page currently exposes a Browser reveal callback to its layout.</summary>
        private bool browserRevealRegistered;

        /// <summary>The address of the project this page last opened, so that only a change of project or organization opens it again.</summary>
        private WorkspaceProjectAddress openedAddress;

        /// <summary>
        /// Registers or releases the layout's Browser reveal callback when Browser availability changes.
        /// </summary>
        /// <param name="firstRender">Whether this is the first completed render of the page.</param>
        /// <returns>The base component's post-render completion.</returns>
        protected override Task OnAfterRenderAsync(bool firstRender)
        {
            var canReveal = !this.isDisposed && this.projectBrowserViewModels.Count > 0;

            if (firstRender || canReveal != this.browserRevealRegistered)
            {
                this.browserRevealRegistered = canReveal;

                this.RegisterBrowserReveal?.Invoke(this, canReveal
                    ? EventCallback.Factory.Create<SysML2.NET.Core.POCO.Root.Elements.IElement>(this,
                        element => this.FocusRestoredElementAsync(element, CancellationToken.None))
                    : default);
            }

            return base.OnAfterRenderAsync(firstRender);
        }

        /// <summary>Forwards explicit browser selection, including a repeated click on the same object.</summary>
        /// <param name="node">The Browser node that raised the selection intent; shared selection is already updated.</param>
        /// <returns>The Properties reveal callback completion, or a completed task after disposal.</returns>
        private Task HandleBrowserSelectionAsync(ProjectBrowserNodeViewModel node) =>
            this.isDisposed ? Task.CompletedTask : this.PropertiesRequested.InvokeAsync();

        /// <summary>
        /// Gets the durable editor state owned by this routed editor page.
        /// </summary>
        private IWorkspaceEditorViewModel WorkspaceEditorViewModel { get; set; }

        /// <summary>
        /// Creates page-owned editor state, attaches Browser ownership and observes URL restorations.
        /// </summary>
        protected override void OnInitialized()
        {
            base.OnInitialized();

            ArgumentNullException.ThrowIfNull(this.WorkspaceEditorViewModelFactory);
            ArgumentNullException.ThrowIfNull(this.ProjectBrowserViewModelFactory);
            ArgumentNullException.ThrowIfNull(this.Logger);

            this.WorkspaceEditorViewModel = this.WorkspaceEditorViewModelFactory()
                                            ?? throw new InvalidOperationException("The Workspace Editor ViewModel factory returned null.");

            try
            {
                this.InitializeExistingProjectBrowserOwnership();
                this.InitializePlaceholderWorkspace();
                this.ObserveUrlRestorations();
            }
            catch
            {
                this.Dispose();

                throw;
            }
        }

        /// <summary>
        /// Opens the project named by the address each time the address names another project or organization, so that a link
        /// or a history step to another project of the same page opens it, then leaves for the page the opening chose: the not
        /// found page for a project that does not exist, the start page without a connection, or the error page when the server
        /// cannot be reached. A change of the other query parameters, such as the selected element, opens nothing.
        /// </summary>
        /// <returns>The completion of the opening.</returns>
        protected override async Task OnParametersSetAsync()
        {
            var address = new WorkspaceProjectAddress(this.Project, this.Organization);

            if (address == this.openedAddress)
            {
                return;
            }

            this.openedAddress = address;

            try
            {
                await this.ProjectViewModel.Open.Execute(address).ToTask(this.closing.Token);
            }
            catch (OperationCanceledException) when (this.closing.IsCancellationRequested)
            {
                return;
            }

            if (this.ProjectViewModel.IsNotFound)
            {
                this.NavigationManager.NotFound();
            }
            else if (this.ProjectViewModel.LeavePath is { } leavePath)
            {
                this.NavigationManager.NavigateTo(leavePath, replace: true);
            }
        }

        /// <summary>
        /// Releases every Project Browser ViewModel still owned by this composition and forgets the opened project.
        /// </summary>
        public void Dispose()
        {
            if (this.isDisposed)
            {
                return;
            }

            this.isDisposed = true;
            this.closing.Cancel();
            this.closing.Dispose();
            this.ProjectViewModel?.Close();
            this.RegisterBrowserReveal?.Invoke(this, default);
            this.subscriptions.Dispose();
            this.DisposeProjectBrowserViewModels();

            foreach (var diagram in this.diagrams.Values)
            {
                diagram.ViewModel.Dispose();
            }

            this.diagrams.Clear();
            this.WorkspaceEditorViewModel?.Dispose();
        }

        /// <summary>
        /// Observes URL restorations supplied by the containing workspace layout.
        /// </summary>
        private void ObserveUrlRestorations()
        {
            if (this.UrlContextService is null)
            {
                return;
            }

            this.subscriptions.Add(
                this.UrlContextService.Restorations
                    .Where(restoration => restoration.SelectedElement is not null
                                          && restoration.ShouldFocusSelectedElement)
                    .Select(restoration => Observable.FromAsync(cancellationToken => this.FocusRestoredElementAsync(
                        restoration.SelectedElement,
                        cancellationToken)))
                    .Concat()
                    .Subscribe(
                        _ => { },
                        exception => this.Logger.LogError(
                            exception,
                            "Project Browser URL focus stopped unexpectedly.")));
        }

        /// <summary>
        /// Focuses the deterministic Project Browser target through the renderer dispatcher.
        /// </summary>
        /// <param name="element">The canonical URL-restored model element.</param>
        /// <param name="cancellationToken">Cancels work after page disposal.</param>
        /// <returns>A task representing renderer dispatch.</returns>
        private Task FocusRestoredElementAsync(
            SysML2.NET.Core.POCO.Root.Elements.IElement element,
            CancellationToken cancellationToken)
        {
            return this.InvokeAsync(() =>
            {
                if (this.isDisposed
                    || cancellationToken.IsCancellationRequested
                    || !this.TryGetRestorationTarget(out var group, out var tab, out var viewModel))
                {
                    return;
                }

                _ = this.WorkspaceEditorViewModel.ActivateTab(group.Id, tab.Id);
                viewModel.FocusElement(element);
            });
        }

        /// <summary>Follows inspection only in the focused group’s active Browser, without activating tabs.</summary>
        /// <param name="viewModel">The Browser instance being rendered.</param>
        /// <returns>Whether this instance is the focused group's active Browser.</returns>
        private bool IsInspectionBrowser(IProjectBrowserViewModel viewModel)
        {
            var group = this.WorkspaceEditorViewModel.FocusedGroup;
            return group is not null && this.TryGetActiveProjectBrowser(group, out _, out var active)
                   && ReferenceEquals(active, viewModel);
        }

        /// <summary>
        /// Selects exactly one Project Browser according to focused, active, and workspace ordering.
        /// </summary>
        /// <param name="group">The group that owns the selected browser tab.</param>
        /// <param name="tab">The selected browser tab.</param>
        /// <param name="viewModel">The exact ViewModel owned by the selected tab.</param>
        /// <returns><see langword="true" /> when a Project Browser target exists.</returns>
        private bool TryGetRestorationTarget(
            out EditorGroupViewModel group,
            out EditorTabItem tab,
            out IProjectBrowserViewModel viewModel)
        {
            var focusedGroup = this.WorkspaceEditorViewModel.FocusedGroup;

            if (focusedGroup is not null
                && (this.TryGetActiveProjectBrowser(focusedGroup, out tab, out viewModel)
                    || this.TryGetFirstProjectBrowser(focusedGroup, out tab, out viewModel)))
            {
                group = focusedGroup;

                return true;
            }

            foreach (var candidateGroup in this.WorkspaceEditorViewModel.Groups)
            {
                if (this.TryGetActiveProjectBrowser(candidateGroup, out tab, out viewModel))
                {
                    group = candidateGroup;

                    return true;
                }
            }

            foreach (var candidateGroup in this.WorkspaceEditorViewModel.Groups)
            {
                if (this.TryGetFirstProjectBrowser(candidateGroup, out tab, out viewModel))
                {
                    group = candidateGroup;

                    return true;
                }
            }

            group = null;
            tab = null;
            viewModel = null;

            return false;
        }

        /// <summary>
        /// Retrieves the active Project Browser in one group when its exact ViewModel is owned here.
        /// </summary>
        /// <param name="group">The candidate editor group.</param>
        /// <param name="tab">The active Project Browser tab.</param>
        /// <param name="viewModel">The exact ViewModel owned by the tab.</param>
        /// <returns><see langword="true" /> when the active tab is an owned Project Browser.</returns>
        private bool TryGetActiveProjectBrowser(
            EditorGroupViewModel group,
            out EditorTabItem tab,
            out IProjectBrowserViewModel viewModel)
        {
            tab = group.ActiveTab;

            if (tab is not null
                && IsProjectBrowserTab(tab)
                && this.projectBrowserViewModels.TryGetValue(tab.Id, out viewModel))
            {
                return true;
            }

            viewModel = null;

            return false;
        }

        /// <summary>
        /// Retrieves the first Project Browser in one group with an exact owned ViewModel.
        /// </summary>
        /// <param name="group">The candidate editor group.</param>
        /// <param name="tab">The first owned Project Browser tab.</param>
        /// <param name="viewModel">The exact ViewModel owned by the tab.</param>
        /// <returns><see langword="true" /> when an owned Project Browser exists in the group.</returns>
        private bool TryGetFirstProjectBrowser(
            EditorGroupViewModel group,
            out EditorTabItem tab,
            out IProjectBrowserViewModel viewModel)
        {
            foreach (var candidateTab in group.Tabs)
            {
                if (IsProjectBrowserTab(candidateTab)
                    && this.projectBrowserViewModels.TryGetValue(candidateTab.Id, out viewModel))
                {
                    tab = candidateTab;

                    return true;
                }
            }

            tab = null;
            viewModel = null;

            return false;
        }

        /// <summary>
        /// Creates ownership for Project Browser tabs already present in durable workspace state.
        /// </summary>
        private void InitializeExistingProjectBrowserOwnership()
        {
            foreach (var tabId in this.WorkspaceEditorViewModel.RenderState.Groups
                         .SelectMany(group => group.Tabs)
                         .Select(tab => tab.Item)
                         .Where(IsProjectBrowserTab)
                         .Select(tab => tab.Id))
            {
                var viewModel = this.CreateProjectBrowserViewModel();

                if (!this.projectBrowserViewModels.TryAdd(tabId, viewModel))
                {
                    viewModel.Dispose();

                    throw new InvalidOperationException(
                        $"Project Browser ownership already exists for editor tab '{tabId}'.");
                }
            }
        }

        /// <summary>
        /// Creates the Figma-sized structural group set only for a fresh workspace and within its configured limit.
        /// </summary>
        private void InitializePlaceholderWorkspace()
        {
            var groups = this.WorkspaceEditorViewModel.Groups;
            this.nextPlaceholderTabNumber = groups.Sum(group => group.Tabs.Count) + 1;

            if (groups.Count != 1 || groups[0].Tabs.Count != 0)
            {
                return;
            }

            var requestedGroupCount = Math.Min(
                DefaultEditorGroupCount,
                this.WorkspaceEditorViewModel.MaximumGroupCount);

            if (this.OpenProjectBrowserTab(groups[0].Id))
            {
                this.nextPlaceholderTabNumber++;
            }

            while (groups.Count < requestedGroupCount
                   && this.WorkspaceEditorViewModel.TryAddGroup(out var group))
            {
                this.OpenPlaceholderTab(group.Id);
            }

            if (groups.Count == DefaultEditorGroupCount)
            {
                this.initialGroupWeights = groups
                    .Select((group, index) => new KeyValuePair<Guid, double>(
                        group.Id,
                        DefaultEditorGroupWeights[index]))
                    .ToDictionary(pair => pair.Key, pair => pair.Value);

                this.OpenInitialGeneralView(groups[2]);
            }
        }

        /// <summary>Replaces the untouched third-panel placeholder after its Browser's canonical model is ready.</summary>
        /// <param name="group">The fresh workspace's third panel.</param>
        private void OpenInitialGeneralView(EditorGroupViewModel group)
        {
            var source = this.projectBrowserViewModels.First();
            var browser = source.Value;
            var placeholder = group.ActiveTab;
            var descriptor = this.DiagramEditors.FindView("general-view");

            if (descriptor is null)
            {
                return;
            }

            this.subscriptions.Add(browser.WhenAnyValue(value => value.IsLoaded).Where(loaded => loaded).Take(1)
                .SelectMany(_ => Observable.FromAsync(() => this.InvokeAsync(() =>
                {
                    if (this.isDisposed || !this.projectBrowserViewModels.TryGetValue(source.Key, out var currentBrowser)
                        || !ReferenceEquals(currentBrowser, browser) || !this.WorkspaceEditorViewModel.Groups.Contains(group)
                        || group.Tabs.Count != 1 || !ReferenceEquals(group.ActiveTab, placeholder)
                        || browser.RootNodes.FirstOrDefault()?.SourceElement is not { } root)
                    {
                        return;
                    }

                    var focused = this.WorkspaceEditorViewModel.FocusedGroup;

                    if (this.OpenDiagram(group.Id, descriptor, root))
                    {
                        _ = this.WorkspaceEditorViewModel.CloseTab(group.Id, placeholder.Id);

                        if (focused is not null)
                        {
                            _ = this.WorkspaceEditorViewModel.FocusGroup(focused.Id);
                        }

                        this.StateHasChanged();
                    }
                })))
                .Subscribe(_ => { }, exception => this.Logger.LogError(exception, "The initial General View could not be opened.")));
        }

        /// <summary>
        /// Creates the generic add-tab actions from the workspace's current coherent rendering state.
        /// </summary>
        /// <returns>The actions available to every editor group.</returns>
        private ActionMenuItem[] CreateAddTabActions()
        {
            return EditorTypes.Concat(this.DiagramEditors.Editors.Select(editor =>
                new EditorTypePresentation(editor.ActionId, editor.Title, editor.ViewTypeKey, editor.Symbol)))
                .Select(editorType => new ActionMenuItem
                {
                    Id = editorType.ActionId,
                    Label = editorType.Label,
                    Symbol = editorType.Symbol
                })
                .ToArray();
        }

        /// <summary>
        /// Handles one composition-owned add-tab action for the exact requesting group.
        /// </summary>
        /// <param name="groupId">The group requesting new editor content.</param>
        /// <param name="item">The selected generic action metadata.</param>
        private void HandleAddTabActionSelected(Guid groupId, ActionMenuItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (this.DiagramEditors.FindAction(item.Id) is { } descriptor)
            {
                this.OpenDiagram(groupId, descriptor);
            }
            else if (item.Id == ProjectBrowserActionId)
            {
                _ = this.OpenProjectBrowserTab(groupId);
            }
        }

        /// <summary>
        /// Resets composition-owned placeholder numbering only after a successful close leaves the entire workspace empty.
        /// </summary>
        /// <param name="tab">The exact tab successfully closed by the editor workspace.</param>
        private void HandleTabClosed(EditorTabItem tab)
        {
            ArgumentNullException.ThrowIfNull(tab);

            if (this.diagrams.Remove(tab.Id, out var diagram))
            {
                diagram.ViewModel.Dispose();
            }

            if (IsProjectBrowserTab(tab)
                && this.projectBrowserViewModels.Remove(tab.Id, out var viewModel))
            {
                viewModel.Dispose();
            }

            if (!this.WorkspaceEditorViewModel.RenderState.Groups
                    .SelectMany(group => group.Tabs)
                    .Any())
            {
                this.nextPlaceholderTabNumber = 1;
            }
        }

        /// <summary>
        /// Attempts to open independently owned Project Browser content in one workspace group.
        /// </summary>
        /// <param name="groupId">The target editor group.</param>
        /// <returns><see langword="true" /> when the Project Browser tab was opened; otherwise, <see langword="false" />.</returns>
        private bool OpenProjectBrowserTab(Guid groupId)
        {
            var viewModel = this.CreateProjectBrowserViewModel();
            var ownershipTransferred = false;

            try
            {
                if (!this.WorkspaceEditorViewModel.TryOpenTab(
                        groupId,
                        "Project Browser",
                        ProjectBrowserViewTypeKey,
                        out var tab))
                {
                    return false;
                }

                if (!this.projectBrowserViewModels.TryAdd(tab.Id, viewModel))
                {
                    _ = this.WorkspaceEditorViewModel.CloseTab(groupId, tab.Id);

                    return false;
                }

                ownershipTransferred = true;

                return true;
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    viewModel.Dispose();
                }
            }
        }

        /// <summary>Opens a registered diagram kind with tab-owned presentation and component dispatch.</summary>
        /// <param name="groupId">The target editor group.</param>
        /// <param name="descriptor">The registered editor kind.</param>
        /// <param name="root">The explicit canonical model root, or null to use the loaded Browser model.</param>
        /// <returns>Whether ownership was transferred to a new diagram tab.</returns>
        private bool OpenDiagram(Guid groupId, DiagramEditorDescriptor descriptor, IElement root = null)
        {
            root ??= this.projectBrowserViewModels.Values.SelectMany(browser => browser.RootNodes).FirstOrDefault()?.SourceElement;
            var viewModel = descriptor.CreateViewModel(root);
            var ownershipTransferred = false;

            try
            {
                if (this.WorkspaceEditorViewModel.TryOpenTab(groupId, descriptor.Title, descriptor.ViewTypeKey, out var tab))
                {
                    this.diagrams.Add(tab.Id, new DiagramEditorSession(descriptor, viewModel));
                    ownershipTransferred = true;
                }

                return ownershipTransferred;
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    viewModel.Dispose();
                }
            }
        }

        /// <summary>Opens a structural placeholder in the specified editor group.</summary>
        /// <param name="groupId">The target editor group.</param>
        private void OpenPlaceholderTab(Guid groupId)
        {
            var title = $"Panel {this.nextPlaceholderTabNumber}";

            if (this.WorkspaceEditorViewModel.TryOpenTab(
                    groupId,
                    title,
                    PlaceholderViewTypeKey,
                    out _))
            {
                this.nextPlaceholderTabNumber++;
            }
        }

        /// <summary>
        /// Checks whether an editor tab selects Project Browser content.
        /// </summary>
        /// <param name="tab">The durable editor tab state.</param>
        /// <returns><see langword="true" /> when the Project Browser should be rendered.</returns>
        private static bool IsProjectBrowserTab(EditorTabItem tab)
        {
            return string.Equals(tab.ViewTypeKey, ProjectBrowserViewTypeKey, StringComparison.Ordinal);
        }

        /// <summary>
        /// Retrieves the exact Project Browser ViewModel owned by one durable editor tab.
        /// </summary>
        /// <param name="tab">The durable Project Browser tab.</param>
        /// <param name="viewModel">The caller-owned ViewModel associated with the tab.</param>
        /// <returns><see langword="true" /> when the tab has an owned Project Browser ViewModel.</returns>
        private bool TryGetProjectBrowserViewModel(
            EditorTabItem tab,
            out IProjectBrowserViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(tab);

            return this.projectBrowserViewModels.TryGetValue(tab.Id, out viewModel);
        }

        /// <summary>
        /// Gets the composition-owned Lucide icon name for one immutable editor tab type.
        /// </summary>
        /// <param name="tab">The canonical editor tab.</param>
        /// <returns>The icon name, or an empty string when the tab type has no composition metadata.</returns>
        private string GetEditorTabIconName(EditorTabItem tab)
        {
            ArgumentNullException.ThrowIfNull(tab);

            if (tab.ViewTypeKey == PlaceholderViewTypeKey)
            {
                return SymbolIconName.Document.ToLucideName();
            }

            var editorType = EditorTypes.FirstOrDefault(candidate => string.Equals(
                candidate.ViewTypeKey,
                tab.ViewTypeKey,
                StringComparison.Ordinal));

            return editorType?.Symbol.ToLucideName() ?? this.DiagramEditors.FindView(tab.ViewTypeKey)?.Symbol.ToLucideName() ?? string.Empty;
        }

        /// <summary>
        /// Creates one Project Browser ViewModel owned by this composition.
        /// </summary>
        /// <returns>The fresh caller-owned ViewModel.</returns>
        private IProjectBrowserViewModel CreateProjectBrowserViewModel()
        {
            return this.ProjectBrowserViewModelFactory()
                   ?? throw new InvalidOperationException("The Project Browser ViewModel factory returned null.");
        }

        /// <summary>
        /// Disposes and forgets all Project Browser ViewModels still owned by this composition.
        /// </summary>
        private void DisposeProjectBrowserViewModels()
        {
            foreach (var viewModel in this.projectBrowserViewModels.Values)
            {
                viewModel.Dispose();
            }

            this.projectBrowserViewModels.Clear();
        }

        /// <summary>
        /// Creates the exact numbered accessible label for one group's add-tab trigger.
        /// </summary>
        /// <param name="groupId">The group represented by the trigger.</param>
        /// <returns>The numbered trigger label.</returns>
        private string GetAddTabAriaLabel(Guid groupId)
        {
            var groups = this.WorkspaceEditorViewModel.RenderState.Groups;

            for (var index = 0; index < groups.Length; index++)
            {
                if (groups[index].Id == groupId)
                {
                    return $"Add tab to Panel {index + 1}";
                }
            }

            return "Add tab to panel";
        }

        /// <summary>
        /// Captures the semantic and visual metadata owned by the Modelling composition for one supported editor type.
        /// </summary>
        /// <param name="ActionId">The menu action identifier.</param>
        /// <param name="Label">The editor label.</param>
        /// <param name="ViewTypeKey">The opaque tab view-type key.</param>
        /// <param name="Symbol">The shared menu and tab symbol.</param>
        private sealed record EditorTypePresentation(
            string ActionId,
            string Label,
            string ViewTypeKey,
            SymbolIconName Symbol);
    }
}
