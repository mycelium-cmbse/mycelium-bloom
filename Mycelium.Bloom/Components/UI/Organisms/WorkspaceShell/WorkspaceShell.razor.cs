// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceShell.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.WorkspaceShell
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Server;
    using Microsoft.Extensions.Options;
    using Microsoft.JSInterop;

    using Mycelium.Bloom.Components.Common;
    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.Model;

    /// <summary>
    /// Represents a reusable top-level engineering workspace layout.
    /// </summary>
    /// <remarks>
    /// The simultaneous three-region layout is intended for component widths above 45rem. At 45rem and below,
    /// the shell exposes one full-width pane at a time through its accessible pane switcher. The compact layout is
    /// supported down to 20rem; narrower embedding widths are outside the supported presentation target.
    /// </remarks>
    public partial class WorkspaceShell : BloomComponentBase, IAsyncDisposable
    {
        /// <summary>
        /// Identifies the workspace pane exposed at compact component widths.
        /// </summary>
        private enum NarrowPane
        {
            /// <summary>
            /// The left navigation pane.
            /// </summary>
            Left,

            /// <summary>
            /// The primary canvas pane.
            /// </summary>
            Main,

            /// <summary>
            /// The right details pane.
            /// </summary>
            Right
        }

        /// <summary>
        /// The stable identifier of the left panel region.
        /// </summary>
        private readonly string leftPanelId = CreateGeneratedId("mb-workspace-navigation");

        /// <summary>
        /// The stable identifier of the main content region.
        /// </summary>
        private readonly string mainContentId = CreateGeneratedId("mb-workspace-canvas");

        /// <summary>
        /// The stable identifier of the right panel region.
        /// </summary>
        private readonly string rightPanelId = CreateGeneratedId("mb-workspace-details");

        /// <summary>
        /// Gets or sets the pane shown by the compact-width pane switcher.
        /// </summary>
        private NarrowPane ActiveNarrowPane { get; set; } = NarrowPane.Main;

        /// <summary>The root used by component-local geometry and focus handling.</summary>
        private ElementReference rootElement;

        /// <summary>The owned browser module and per-instance interaction registration.</summary>
        private IJSObjectReference module, interaction;

        /// <summary>The callback reference owned by this shell.</summary>
        private DotNetObjectReference<WorkspaceShell> selfReference;

        /// <summary>The single in-flight browser initialization.</summary>
        private Task initialization;

        /// <summary>Ends pending imports and prevents callbacks after shell teardown.</summary>
        private readonly CancellationTokenSource lifetime = new();

        /// <summary>Gets or sets the circuit timeout for cancellable browser calls.</summary>
        [Inject]
        private IOptions<CircuitOptions> CircuitOptions { get; set; }

        /// <summary>Gets or sets the logger for interrupted browser interactions.</summary>
        [Inject]
        private ILogger<WorkspaceShell> Logger { get; set; }

        /// <summary>Gets or sets the browser runtime for geometry and pointer capture.</summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>Gets or sets whether the mounted right region is folded and inert.</summary>
        [Parameter]
        public bool RightPanelCollapsed { get; set; }

        /// <summary>Gets or sets whether the right region exposes a generic resize separator.</summary>
        [Parameter]
        public bool RightPanelResizable { get; set; }

        /// <summary>Gets or sets the caller-owned preferred right width in CSS pixels.</summary>
        [Parameter]
        public double RightPanelWidth { get; set; } = DetailsPanelSizing.MinimumWidth;

        /// <summary>Gets or sets the callback for a completed user resize.</summary>
        [Parameter]
        public EventCallback<double> RightPanelWidthChanged { get; set; }

        /// <summary>Gets or sets the minimum right width in CSS pixels.</summary>
        [Parameter]
        public double RightPanelMinimumWidth { get; set; } = 260;

        /// <summary>Gets or sets the maximum right width before responsive constraints.</summary>
        [Parameter]
        public double RightPanelMaximumWidth { get; set; } = 600;

        /// <summary>Gets or sets the preferred minimum central content width.</summary>
        [Parameter]
        public double MinimumMainContentWidth { get; set; } = 320;

        /// <summary>Gets or sets the accessible separator action label.</summary>
        [Parameter]
        public string RightPanelResizeLabel { get; set; } = "Resize right panel";

        /// <summary>Gets or sets an optional focus-return control for folded content.</summary>
        [Parameter]
        public string RightPanelFocusReturnId { get; set; }

        /// <summary>Gets or sets an optional stable identifier for the right region boundary.</summary>
        [Parameter]
        public string RightPanelTestId { get; set; }

        /// <summary>Reveals the right pane in the compact switcher without changing controlled collapse state.</summary>
        public void RevealRightPanel()
        {
            if (!this.lifetime.IsCancellationRequested && this.ShouldRenderRightPanel())
            {
                this.ActiveNarrowPane = NarrowPane.Right;
                this.StateHasChanged();
            }
        }

        /// <summary>Reveals the main workspace after an explicit navigation action from a compact side pane.</summary>
        public void RevealMainContent()
        {
            if (!this.lifetime.IsCancellationRequested)
            {
                this.ActiveNarrowPane = NarrowPane.Main;
                this.StateHasChanged();
            }
        }

        /// <summary>Forwards a bounded user resize to the sole preferred-width authority.</summary>
        /// <param name="width">The measured user-selected width in CSS pixels.</param>
        /// <returns>The controlled width callback.</returns>
        [JSInvokable]
        public Task CommitRightPanelWidth(double width)
        {
            return !this.lifetime.IsCancellationRequested && this.RightPanelResizable && !this.RightPanelCollapsed
                   && this.ShouldRenderRightPanel() && double.IsFinite(width)
                ? this.RightPanelWidthChanged.InvokeAsync(Math.Clamp(width, this.RightPanelMinimumWidth, this.RightPanelMaximumWidth))
                : Task.CompletedTask;
        }

        /// <summary>Initializes optional browser interaction and applies controlled parameters after rendering.</summary>
        /// <param name="firstRender">Whether this is the component's first completed render.</param>
        /// <returns>A task that completes after browser initialization and controlled parameter updates.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (this.lifetime.IsCancellationRequested || (!this.RightPanelResizable && !this.RightPanelCollapsed && this.initialization is null))
            {
                return;
            }

            this.initialization ??= this.InitializeInteractionAsync();
            await this.initialization;

            if (!this.lifetime.IsCancellationRequested && this.interaction is not null)
            {
                await this.interaction.InvokeVoidAsync("update", this.RightPanelWidth, this.RightPanelMinimumWidth,
                    this.RightPanelMaximumWidth, this.MinimumMainContentWidth, this.RightPanelFocusReturnId);
            }
        }

        /// <summary>Imports the optional browser module and retains any registration that finishes during teardown.</summary>
        /// <returns>Completion of the single registration attempt.</returns>
        private async Task InitializeInteractionAsync()
        {
            using var import = CancellationTokenSource.CreateLinkedTokenSource(this.lifetime.Token);
            import.CancelAfter(this.CircuitOptions.Value.JSInteropDefaultCallTimeout);

            try
            {
                this.module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", import.Token, "./Components/UI/Organisms/WorkspaceShell/WorkspaceShell.razor.js");

                if (!this.lifetime.IsCancellationRequested && this.module is not null)
                {
                    this.selfReference = DotNetObjectReference.Create(this);
                    this.interaction = await this.module.InvokeAsync<IJSObjectReference>("create", this.rootElement, this.selfReference);
                }
            }
            catch (OperationCanceledException exception) when (exception.CancellationToken == import.Token && this.lifetime.IsCancellationRequested)
            {
                this.Logger.LogDebug(exception, "Workspace interaction import was cancelled during teardown.");
            }
            catch (JSDisconnectedException exception)
            {
                this.Logger.LogDebug(exception, "The circuit disconnected during workspace interaction registration.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not initialize workspace interactions. Panel resizing and focus restoration are unavailable.");
            }
        }

        /// <summary>Releases geometry observation, pointer capture and browser callback references.</summary>
        /// <returns>A task that completes after the owned browser resources have been released.</returns>
        public async ValueTask DisposeAsync()
        {
            if (this.lifetime.IsCancellationRequested)
            {
                return;
            }

            try
            {
                await this.lifetime.CancelAsync();

                if (this.initialization is not null)
                {
                    await this.initialization;
                }

                await this.ReleaseInteractionAsync();
            }
            finally
            {
                this.selfReference?.Dispose();
                this.lifetime.Dispose();
                GC.SuppressFinalize(this);
            }
        }

        /// <summary>Detaches listeners under the normal circuit timeout and releases both browser references.</summary>
        /// <returns>Completion of browser cleanup independent of import cancellation.</returns>
        private async Task ReleaseInteractionAsync()
        {
            try
            {
                await using var ownedModule = this.module;
                await using var ownedInteraction = this.interaction;

                if (ownedInteraction is not null)
                {
                    using var deadline = new CancellationTokenSource(this.CircuitOptions.Value.JSInteropDefaultCallTimeout);
                    await ownedInteraction.InvokeVoidAsync("dispose", deadline.Token);
                }
            }
            catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException or ObjectDisposedException)
            {
                this.Logger.LogDebug(exception, "The browser was unavailable during workspace interaction cleanup.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not release workspace interaction resources.");
            }
        }

        /// <summary>
        /// Gets or sets the accessible label of the workspace.
        /// </summary>
        [Parameter]
        public string AriaLabel { get; set; } = "Engineering workspace";

        /// <summary>
        /// Gets or sets the accessible label of the header region.
        /// </summary>
        [Parameter]
        public string HeaderAriaLabel { get; set; } = "Workspace header";

        /// <summary>
        /// Gets or sets the accessible label of the left panel.
        /// </summary>
        [Parameter]
        public string LeftPanelAriaLabel { get; set; } = "Workspace navigation";

        /// <summary>
        /// Gets or sets the accessible label of the main content region.
        /// </summary>
        [Parameter]
        public string MainContentAriaLabel { get; set; } = "Workspace content";

        /// <summary>
        /// Gets or sets the accessible label of the right panel.
        /// </summary>
        [Parameter]
        public string RightPanelAriaLabel { get; set; } = "Workspace details";

        /// <summary>
        /// Gets or sets the accessible label of the status region.
        /// </summary>
        [Parameter]
        public string StatusBarAriaLabel { get; set; } = "Workspace status";

        /// <summary>
        /// Gets or sets the visible compact-switcher label for the left panel.
        /// </summary>
        [Parameter]
        public string CompactLeftPanelLabel { get; set; } = "Navigation";

        /// <summary>
        /// Gets or sets the visible compact-switcher label for the primary content.
        /// </summary>
        [Parameter]
        public string CompactMainContentLabel { get; set; } = "Canvas";

        /// <summary>
        /// Gets or sets the visible compact-switcher label for the right panel.
        /// </summary>
        [Parameter]
        public string CompactRightPanelLabel { get; set; } = "Details";

        /// <summary>
        /// Gets or sets a value indicating whether the shell uses its full-application presentation.
        /// </summary>
        /// <remarks>
        /// The embedded presentation remains the default for compatibility with existing consumers.
        /// </remarks>
        [Parameter]
        public bool FullApplication { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the left panel is visible.
        /// </summary>
        [Parameter]
        public bool LeftPanelVisible { get; set; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether the left panel uses its collapsed desktop width.
        /// </summary>
        [Parameter]
        public bool LeftPanelCollapsed { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the right panel is visible.
        /// </summary>
        [Parameter]
        public bool RightPanelVisible { get; set; } = true;

        /// <summary>
        /// Gets or sets optional workspace header content.
        /// </summary>
        [Parameter]
        public RenderFragment Header { get; set; }

        /// <summary>
        /// Gets or sets optional left navigation or sidebar content.
        /// </summary>
        [Parameter]
        public RenderFragment LeftPanel { get; set; }

        /// <summary>
        /// Gets or sets the primary workspace content.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public RenderFragment MainContent { get; set; }

        /// <summary>
        /// Gets or sets optional right detail or inspector content.
        /// </summary>
        [Parameter]
        public RenderFragment RightPanel { get; set; }

        /// <summary>
        /// Gets or sets optional bottom status content.
        /// </summary>
        [Parameter]
        public RenderFragment StatusBar { get; set; }

        /// <summary>
        /// Gets or sets optional content layered over the workspace.
        /// </summary>
        [Parameter]
        public RenderFragment OverlayContent { get; set; }

        /// <summary>
        /// Validates controlled panel sizing and selects the main pane when the active side pane is unavailable.
        /// </summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            this.ValidateRightPanelSizing(this.RightPanelWidth, this.RightPanelMinimumWidth, this.RightPanelMaximumWidth, this.MinimumMainContentWidth);

            if ((this.ActiveNarrowPane == NarrowPane.Left && !this.ShouldRenderLeftPanel())
                || (this.ActiveNarrowPane == NarrowPane.Right && (!this.ShouldRenderRightPanel() || this.RightPanelCollapsed)))
            {
                this.ActiveNarrowPane = NarrowPane.Main;
            }
        }

        /// <summary>Validates opt-in panel sizing before workspace layout is rendered.</summary>
        /// <param name="rightPanelWidth">The preferred right-panel width.</param>
        /// <param name="rightPanelMinimumWidth">The minimum right-panel width.</param>
        /// <param name="rightPanelMaximumWidth">The maximum right-panel width.</param>
        /// <param name="minimumMainContentWidth">The minimum center-region width.</param>
        private void ValidateRightPanelSizing(double rightPanelWidth, double rightPanelMinimumWidth,
            double rightPanelMaximumWidth, double minimumMainContentWidth)
        {
            if (this.RightPanelResizable)
            {
                if (!double.IsFinite(rightPanelWidth))
                {
                    throw new ArgumentOutOfRangeException(nameof(rightPanelWidth), rightPanelWidth, "Panel width must be finite.");
                }
                if (!double.IsFinite(rightPanelMinimumWidth) || rightPanelMinimumWidth <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(rightPanelMinimumWidth), rightPanelMinimumWidth, "Minimum width must be finite and greater than zero.");
                }
                if (!double.IsFinite(rightPanelMaximumWidth) || rightPanelMaximumWidth < rightPanelMinimumWidth)
                {
                    throw new ArgumentOutOfRangeException(nameof(rightPanelMaximumWidth), rightPanelMaximumWidth, "Maximum width must be finite and at least the minimum width.");
                }
                if (!double.IsFinite(minimumMainContentWidth) || minimumMainContentWidth < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(minimumMainContentWidth), minimumMainContentWidth, "Minimum content width must be finite and nonnegative.");
                }
            }
        }

        /// <summary>
        /// Gets the final CSS class list applied to the workspace shell.
        /// </summary>
        /// <returns>The workspace-shell CSS class list.</returns>
        private string GetCssClass()
        {
            return this.BuildRootCssClass(
                "mb-workspace-shell",
                CssClassBuilder.When(
                    "mb-workspace-shell--full-application",
                    this.FullApplication),
                CssClassBuilder.When(
                    "mb-workspace-shell--left-panel-collapsed",
                    this.LeftPanelCollapsed),
                CssClassBuilder.When("mb-workspace-shell--right-resizable", this.RightPanelResizable));
        }

        /// <summary>
        /// Gets a value indicating whether the left panel has content and is visible.
        /// </summary>
        /// <returns>True when the left panel should render; otherwise, false.</returns>
        private bool ShouldRenderLeftPanel()
        {
            return this.LeftPanelVisible && this.LeftPanel is not null;
        }

        /// <summary>
        /// Gets a value indicating whether the right panel has content and is visible.
        /// </summary>
        /// <returns>True when the right panel should render; otherwise, false.</returns>
        private bool ShouldRenderRightPanel()
        {
            return this.RightPanelVisible && this.RightPanel is not null;
        }

        /// <summary>
        /// Gets a value indicating whether compact widths need pane-selection controls.
        /// </summary>
        /// <returns>True when at least one optional side pane is present; otherwise, false.</returns>
        private bool ShouldRenderPaneSwitcher()
        {
            return this.ShouldRenderLeftPanel() || this.ShouldRenderRightPanel();
        }

        /// <summary>
        /// Selects the pane exposed at compact component widths.
        /// </summary>
        /// <param name="pane">The pane requested by the user.</param>
        private void SelectNarrowPane(NarrowPane pane)
        {
            this.ActiveNarrowPane = pane;
        }

        /// <summary>
        /// Gets a string-valued pressed state for a compact pane button.
        /// </summary>
        /// <param name="pane">The represented pane.</param>
        /// <returns>True when the pane is active; otherwise, false.</returns>
        private string GetPaneAriaPressed(NarrowPane pane)
        {
            return this.ActiveNarrowPane == pane ? "true" : "false";
        }

        /// <summary>
        /// Gets the CSS classes for a compact pane button.
        /// </summary>
        /// <param name="pane">The represented pane.</param>
        /// <returns>The pane-button class list.</returns>
        private string GetPaneButtonCssClass(NarrowPane pane)
        {
            return CssClassBuilder.Build(
                "mb-workspace-shell__pane-button",
                CssClassBuilder.When(
                    "mb-workspace-shell__pane-button--active",
                    this.ActiveNarrowPane == pane));
        }
    }
}
