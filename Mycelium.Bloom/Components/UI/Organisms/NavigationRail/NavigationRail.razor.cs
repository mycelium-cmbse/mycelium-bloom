// ------------------------------------------------------------------------------------------------
// <copyright file="NavigationRail.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.NavigationRail
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Server;
    using Microsoft.Extensions.Options;
    using Microsoft.JSInterop;

    using Mycelium.Bloom.Components.Common;
    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.NavigationRail;

    /// <summary>
    /// Presents data-driven application destinations from reactive navigation state.
    /// </summary>
    public sealed partial class NavigationRail : BloomReactiveComponentBase<INavigationRailViewModel>, IAsyncDisposable
    {
        /// <summary>
        /// Gets the available presentation modes in display order.
        /// </summary>
        private static readonly NavigationRailPresentationMode[] PresentationModes =
            Enum.GetValues<NavigationRailPresentationMode>();

        /// <summary>
        /// Cancels pending browser calls when the rail leaves the renderer.
        /// </summary>
        private readonly CancellationTokenSource lifetime = new();

        /// <summary>
        /// A value indicating whether the pointer is currently over this component instance.
        /// </summary>
        private bool isPointerOver;

        /// <summary>
        /// A value indicating whether the trigger-anchored sidebar control menu is open.
        /// </summary>
        private bool isSidebarControlMenuOpen;

        /// <summary>
        /// A value indicating whether component disposal has begun.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// The navigation landmark that owns the delegated activation listeners.
        /// </summary>
        private ElementReference root;

        /// <summary>
        /// The single registration task shared by rendering and disposal.
        /// </summary>
        private Task<IJSObjectReference> initialization;

        /// <summary>
        /// The persistent layout collapse state most recently reported to the owning composition.
        /// </summary>
        private bool? reportedCollapsedState;

        /// <summary>
        /// Gets or sets the runtime for the rail-local activation listeners.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>
        /// Gets or sets the circuit timeout that explicit interop cancellation tokens otherwise replace.
        /// </summary>
        [Inject]
        private IOptions<CircuitOptions> CircuitOptions { get; set; }

        /// <summary>
        /// Gets or sets the logger for interrupted browser interactions.
        /// </summary>
        [Inject]
        private ILogger<NavigationRail> Logger { get; set; }

        /// <summary>
        /// Gets or sets the layout-owned URL context for rendering and activation.
        /// </summary>
        [CascadingParameter]
        private IWorkspaceUrlContextService UrlContextService { get; set; }

        /// <summary>
        /// Gets the ViewModel required while rendering an assigned rail.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Thrown when rail interaction is attempted without an assigned ViewModel.
        /// </exception>
        private INavigationRailViewModel RequiredViewModel =>
            this.ViewModel
            ?? throw new InvalidOperationException(
                $"{nameof(NavigationRail)} requires an {nameof(INavigationRailViewModel)}.");

        /// <summary>
        /// Gets a value indicating whether this component currently uses its icon-first presentation.
        /// </summary>
        private bool IsLayoutCollapsed => this.RequiredViewModel.PresentationMode switch
        {
            NavigationRailPresentationMode.Expanded => false,
            NavigationRailPresentationMode.Collapsed => true,
            NavigationRailPresentationMode.ExpandOnHover => true,
            _ => throw CreateInvalidPresentationModeException(this.RequiredViewModel.PresentationMode)
        };

        /// <summary>
        /// Gets a value indicating whether this component temporarily expands over the editor workspace.
        /// </summary>
        private bool IsOverlayExpanded => this.RequiredViewModel.PresentationMode
                                          == NavigationRailPresentationMode.ExpandOnHover
                                          && this.isPointerOver;

        /// <summary>
        /// Gets a value indicating whether the rail stays in overlay positioning throughout hover mode.
        /// </summary>
        private bool IsHoverOverlayMode => this.RequiredViewModel.PresentationMode
                                           == NavigationRailPresentationMode.ExpandOnHover;

        /// <summary>
        /// Gets a value indicating whether labels are hidden for the current visual presentation.
        /// </summary>
        private bool IsVisuallyCollapsed => this.IsLayoutCollapsed && !this.IsOverlayExpanded;

        /// <summary>
        /// Gets or sets the accessible label of the navigation region.
        /// </summary>
        [Parameter]
        public string AriaLabel { get; set; } = "Workspace navigation";

        /// <summary>
        /// Gets or sets the callback invoked when the persistent rail width reservation changes.
        /// </summary>
        [Parameter]
        public EventCallback<bool> LayoutCollapsedChanged { get; set; }

        /// <summary>
        /// Releases the rail listeners and module after any pending registration finishes.
        /// </summary>
        /// <returns>The asynchronous cleanup operation.</returns>
        public async ValueTask DisposeAsync()
        {
            var pending = this.initialization;
            this.initialization = null;
            this.Dispose();

            if (pending is not null && await pending is { } module)
            {
                await this.ReleaseLinksAsync(module, true);
            }
        }

        /// <summary>
        /// Reports layout changes independently of the optional activation listeners.
        /// </summary>
        /// <param name="firstRender">Whether this is the first completed render.</param>
        /// <returns>The layout notification and registration operation.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (this.isDisposed || this.ViewModel is null)
            {
                return;
            }

            if (this.UrlContextService is not null)
            {
                this.initialization ??= this.RegisterLinksAsync();
            }

            var isCollapsed = this.IsLayoutCollapsed;

            if (this.LayoutCollapsedChanged.HasDelegate && this.reportedCollapsedState != isCollapsed)
            {
                this.reportedCollapsedState = isCollapsed;
                await this.LayoutCollapsedChanged.InvokeAsync(isCollapsed);
            }

            if (this.initialization is not null)
            {
                await this.initialization;
            }
        }

        /// <summary>
        /// Releases component-owned reactive observation without disposing the caller-owned ViewModel.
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

            if (disposing)
            {
                this.lifetime.Cancel();
                this.lifetime.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Gets the final CSS class list applied to the rail.
        /// </summary>
        /// <returns>The navigation-rail CSS class list.</returns>
        private string GetCssClass()
        {
            return this.BuildRootCssClass(
                "mb-navigation-rail",
                CssClassBuilder.When("mb-navigation-rail--collapsed", this.IsVisuallyCollapsed),
                CssClassBuilder.When("mb-navigation-rail--hover-overlay", this.IsHoverOverlayMode),
                CssClassBuilder.When("mb-navigation-rail--overlay-expanded", this.IsOverlayExpanded));
        }

        /// <summary>
        /// Gets the final CSS class list applied to a destination.
        /// </summary>
        /// <param name="item">The destination.</param>
        /// <returns>The destination CSS class list.</returns>
        private string GetItemCssClass(NavigationRailItem item)
        {
            return CssClassBuilder.Build(
                "mb-navigation-rail__link",
                CssClassBuilder.When("mb-navigation-rail__link--active", this.IsSelected(item)));
        }

        /// <summary>
        /// Gets the current-page state for a destination.
        /// </summary>
        /// <param name="item">The destination.</param>
        /// <returns>Page for the selected destination; otherwise, null.</returns>
        private string GetAriaCurrent(NavigationRailItem item)
        {
            return this.IsSelected(item) ? "page" : null;
        }

        /// <summary>
        /// Gets the supplementary pointer hint for an icon-only destination.
        /// </summary>
        /// <param name="item">The destination.</param>
        /// <returns>The destination label when collapsed; otherwise, null.</returns>
        private string GetItemTitle(NavigationRailItem item)
        {
            return this.IsVisuallyCollapsed ? item.Label : null;
        }

        /// <summary>
        /// Gets the rail link with the current project, organization and selection when the destination accepts them.
        /// </summary>
        /// <param name="item">The canonical navigation destination.</param>
        /// <returns>The rendered destination URI.</returns>
        private string GetDestinationHref(NavigationRailItem item)
        {
            return string.IsNullOrWhiteSpace(item.Href) || this.UrlContextService is null
                ? item.Href
                : this.UrlContextService.GetDestinationUri(item.Href);
        }

        /// <summary>
        /// Gets the query keys the destination can receive from the browser address.
        /// </summary>
        /// <param name="item">The canonical navigation destination.</param>
        /// <returns>The allowed keys, or none for disabled and non-workspace links.</returns>
        private (string Project, string Organization, string Selection) GetTransferableParameters(NavigationRailItem item) =>
            string.IsNullOrWhiteSpace(item.Href) || this.UrlContextService is null ? default : this.UrlContextService.GetTransferableParameters(item.Href);

        /// <summary>
        /// Attaches capture listeners before Blazor or the browser follows a workspace anchor.
        /// </summary>
        /// <returns>The registered module, or null when the rail must rely on the rendered links.</returns>
        private async Task<IJSObjectReference> RegisterLinksAsync()
        {
            var timeout = this.CircuitOptions.Value.JSInteropDefaultCallTimeout;
            using var deadline = new CancellationTokenSource(timeout);
            using var calls = CancellationTokenSource.CreateLinkedTokenSource(this.lifetime.Token, deadline.Token);
            IJSObjectReference module = null;
            var registering = false;

            try
            {
                module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", calls.Token, "./Components/UI/Organisms/NavigationRail/NavigationRail.razor.js");

                if (module is not null && !this.isDisposed)
                {
                    registering = true;
                    deadline.CancelAfter(timeout);
                    await module.InvokeVoidAsync("register", calls.Token, this.root);

                    return module;
                }
            }
            catch (OperationCanceledException exception) when (exception.CancellationToken == calls.Token && calls.IsCancellationRequested)
            {
                if (deadline.IsCancellationRequested)
                {
                    this.Logger.LogWarning(exception, "Rail activation timed out. Using the rendered links.");
                }
            }
            catch (JSDisconnectedException exception)
            {
                this.Logger.LogDebug(exception, "The circuit disconnected before rail activation was registered.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not initialize rail activation. Using the rendered links.");
            }

            if (module is not null)
            {
                await this.ReleaseLinksAsync(module, registering);
            }

            return null;
        }

        /// <summary>
        /// Detaches listeners even when registration completed without an acknowledgement.
        /// </summary>
        /// <param name="owned">The module to release.</param>
        /// <param name="detach">Whether registration could have attached listeners.</param>
        /// <returns>The listener and module cleanup operation.</returns>
        private async Task ReleaseLinksAsync(IJSObjectReference owned, bool detach)
        {
            try
            {
                await using (owned)
                {
                    if (detach)
                    {
                        await owned.InvokeVoidAsync("dispose", this.root);
                    }
                }
            }
            catch (Exception exception) when (exception is JSDisconnectedException or ObjectDisposedException)
            {
                this.Logger.LogDebug(exception, "The browser was unavailable during rail cleanup.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not release rail activation resources.");
            }
        }

        /// <summary>
        /// Gets the label of a presentation mode.
        /// </summary>
        /// <param name="mode">The mode.</param>
        /// <returns>The user-facing mode label.</returns>
        private static string GetPresentationModeLabel(NavigationRailPresentationMode mode)
        {
            return mode switch
            {
                NavigationRailPresentationMode.Expanded => "Expanded",
                NavigationRailPresentationMode.Collapsed => "Collapsed",
                NavigationRailPresentationMode.ExpandOnHover => "Expand on hover",
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
            };
        }

        /// <summary>
        /// Determines whether a destination owns the selected state.
        /// </summary>
        /// <param name="item">The destination.</param>
        /// <returns>True when the destination is selected.</returns>
        private bool IsSelected(NavigationRailItem item)
        {
            return string.Equals(
                item.Id,
                this.RequiredViewModel.SelectedItem?.Id,
                StringComparison.Ordinal);
        }

        /// <summary>
        /// Determines whether a divider belongs immediately before an item.
        /// </summary>
        /// <param name="itemIndex">The item index in selector-defined order.</param>
        /// <returns>True when the item's group differs from the preceding item's group.</returns>
        private bool StartsNewGroup(int itemIndex)
        {
            var items = this.RequiredViewModel.NavigationItems;

            return itemIndex > 0
                && !string.Equals(
                    items[itemIndex - 1].GroupKey,
                    items[itemIndex].GroupKey,
                    StringComparison.Ordinal);
        }

        /// <summary>
        /// Reconciles menu dismissal and keyboard-open requests from Blueprint.
        /// </summary>
        /// <param name="isOpen">Whether the sidebar control menu should be open.</param>
        private void HandleSidebarControlMenuOpenChanged(bool isOpen)
        {
            this.isSidebarControlMenuOpen = isOpen;
        }

        /// <summary>
        /// Assigns the persistent presentation mode through the ViewModel contract.
        /// </summary>
        /// <param name="mode">The presentation mode selected by the user.</param>
        private void SetPresentationMode(NavigationRailPresentationMode mode)
        {
            this.RequiredViewModel.PresentationMode = mode;

            if (mode == NavigationRailPresentationMode.ExpandOnHover)
            {
                this.isPointerOver = false;
            }

            this.isSidebarControlMenuOpen = false;
        }

        /// <summary>
        /// Applies this component instance's transient pointer-enter state.
        /// </summary>
        private void HandlePointerEntered()
        {
            this.isPointerOver = true;
        }

        /// <summary>
        /// Applies this component instance's transient pointer-leave state.
        /// </summary>
        private void HandlePointerExited()
        {
            this.isPointerOver = false;
        }

        /// <summary>
        /// Gets the CSS class list for a sidebar-control option.
        /// </summary>
        /// <param name="mode">The mode.</param>
        /// <returns>The option CSS class list.</returns>
        private string GetSidebarControlItemCssClass(NavigationRailPresentationMode mode)
        {
            return CssClassBuilder.Build(
                "mb-navigation-rail__control-option",
                CssClassBuilder.When(
                    "mb-navigation-rail__control-option--selected [font-weight:--theme(--font-weight-label-xs)]",
                    this.IsPresentationModeSelected(mode)));
        }

        /// <summary>
        /// Determines whether a presentation mode represents the reactive state.
        /// </summary>
        /// <param name="mode">The mode.</param>
        /// <returns>True when the mode is selected.</returns>
        private bool IsPresentationModeSelected(NavigationRailPresentationMode mode)
        {
            return mode == this.RequiredViewModel.PresentationMode;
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
