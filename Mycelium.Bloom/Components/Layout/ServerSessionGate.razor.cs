// ------------------------------------------------------------------------------------------------
// <copyright file="ServerSessionGate.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Layout
{
    using System.Reactive.Threading.Tasks;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Components.Pages;
    using Mycelium.Bloom.ViewModel.Session;

    /// <summary>
    /// Opens the connection to the server that the first segment of the address names, before any page of that server is
    /// shown, so that a refreshed or shared page works on the same server, and shows meanwhile that it connects to that server.
    /// A page whose address names no server is shown at once; when the named server cannot be opened, the start page is shown
    /// instead, with that server filled in.
    /// </summary>
    public sealed partial class ServerSessionGate
    {
        /// <summary>
        /// Whether the component was released while the connection was being opened, so that a late failure does not take the
        /// user away from the page they went to meanwhile.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// Gets or sets the pages shown once the connection is open.
        /// </summary>
        [Parameter]
        public RenderFragment ChildContent { get; set; }

        /// <summary>
        /// Gets or sets the first segment of the base address, which names the server when the address works on one.
        /// </summary>
        [Parameter]
        public string BaseSegment { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates the gate state owned by this component.
        /// </summary>
        [Inject]
        private Func<IServerSessionGateViewModel> ViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the navigation manager that opens the start page when the server cannot be opened.
        /// </summary>
        [Inject]
        private NavigationManager NavigationManager { get; set; }

        /// <summary>
        /// Creates the gate state for the base segment of the address.
        /// </summary>
        protected override void OnInitialized()
        {
            this.ViewModel = this.ViewModelFactory();
            this.ViewModel.BaseSegment = this.BaseSegment;
            base.OnInitialized();
        }

        /// <summary>
        /// Opens the connection once the circuit is interactive, so that the prerendering does not open one that it throws
        /// away, and leaves for the start page, with the server filled in, when the server cannot be opened.
        /// </summary>
        /// <returns>The completion of the opening.</returns>
        protected override async Task OnInitializedAsync()
        {
            if (this.ViewModel.ShowsPages || !this.RendererInfo.IsInteractive)
            {
                return;
            }

            if (!await this.ViewModel.Open.Execute().ToTask() && !this.isDisposed)
            {
                this.NavigationManager.NavigateTo($"/?{ServerConnection.ServerQuery}={this.BaseSegment}", forceLoad: true, replace: true);
            }
        }

        /// <summary>
        /// Releases the gate state.
        /// </summary>
        /// <param name="disposing">Whether the call comes from <see cref="IDisposable.Dispose" />.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.isDisposed = true;
                this.ViewModel?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
