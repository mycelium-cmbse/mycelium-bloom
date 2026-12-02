// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramCanvasHost.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.Diagram
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.JSInterop;

    using NativeDiagramCanvas = Blazor.Diagrams.Components.DiagramCanvas;

    /// <summary>Orders library canvas initialization before its observer and interop-reference cleanup.</summary>
    /// <remarks>
    /// This adapter must inherit the library canvas to preserve its cascading graph, JS observer and asynchronous lifetime.
    /// It cannot also inherit BloomReactiveComponentBase; the surrounding DiagramCanvas owns reactive tab binding instead.
    /// </remarks>
    public sealed class DiagramCanvasHost : NativeDiagramCanvas, IAsyncDisposable
    {
        /// <summary>The library's in-flight first-render initialization.</summary>
        private Task initialization = Task.CompletedTask;

        /// <summary>The shared asynchronous cleanup operation.</summary>
        private Task disposal;

        /// <summary>Prevents another render from starting after cleanup begins.</summary>
        private bool disposed;

        /// <summary>The browser helper owned by this mounted native canvas.</summary>
        private IJSObjectReference interactionModule;

        /// <summary>The browser listener lifetime owned by this mount.</summary>
        private IJSObjectReference interactionHandle;

        /// <summary>Gets or sets the interaction dispatcher borrowed from this mount.</summary>
        [CascadingParameter]
        public IDiagramPointerBehavior Interaction { get; set; }

        /// <summary>Tracks the library's initial bounds query and observer registration.</summary>
        /// <param name="firstRender">Whether this is the initial interactive render.</param>
        /// <returns>Completion of library canvas initialization.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (this.disposed)
            {
                return;
            }

            if (firstRender)
            {
                this.initialization = this.InitializeAsync();
                await this.initialization;
            }
            else
            {
                await base.OnAfterRenderAsync(false);
            }
        }

        /// <summary>Releases the library resources after any pending registration completes.</summary>
        /// <returns>The idempotent cleanup operation.</returns>
        public new ValueTask DisposeAsync() => new(this.disposal ??= this.DisposeCoreAsync());

        /// <summary>Checks whether browser focus remains inside the mounted diagram.</summary>
        /// <returns>Whether a diagram element owns browser focus.</returns>
        public async ValueTask<bool> HasFocusAsync()
        {
            try
            {
                return this.interactionHandle is not null && await this.interactionHandle.InvokeAsync<bool>("hasFocus");
            }
            catch (JSDisconnectedException)
            {
                return false;
            }
        }

        /// <summary>Measures the current focused descendant without installing another event bridge.</summary>
        /// <returns>The current owned geometry, or null after focus leaves or the mount ends.</returns>
        public async ValueTask<DiagramFocusMeasurement> MeasureFocusAsync()
        {
            await this.initialization;

            try
            {
                return !this.disposed && this.interactionHandle is not null
                    ? await this.interactionHandle.InvokeAsync<DiagramFocusMeasurement>("measureFocus")
                    : null;
            }
            catch (JSDisconnectedException)
            {
                return null;
            }
        }

        /// <summary>Checks focus identity and geometry again before applying an asynchronous measurement.</summary>
        /// <param name="version">The browser measurement being completed.</param>
        /// <returns>Whether focus and both rectangles still belong to that measurement.</returns>
        public async ValueTask<bool> IsFocusCurrentAsync(long version)
        {
            try
            {
                return !this.disposed && this.interactionHandle is not null && await this.interactionHandle.InvokeAsync<bool>("isFocusCurrent", version);
            }
            catch (JSDisconnectedException)
            {
                return false;
            }
        }

        /// <summary>Releases browser capture after .NET cancels interaction.</summary>
        /// <returns>Completion of browser-owned capture cleanup.</returns>
        public async ValueTask ReleasePointerCaptureAsync()
        {
            try
            {
                if (this.interactionHandle is not null)
                {
                    await this.interactionHandle.InvokeVoidAsync("release");
                }
            }
            catch (JSDisconnectedException)
            {
                // The disconnected browser already owns any remaining cleanup.
            }
        }
        /// <summary>Highlights one accepted graphical occurrence without changing its presentation or selection.</summary>
        /// <param name="occurrenceId">The accepted view-local occurrence identity.</param>
        /// <returns>Completion of the browser-owned feedback request.</returns>
        public async ValueTask HighlightPlacementAsync(Guid occurrenceId)
        {
            await this.initialization;

            try
            {
                if (!this.disposed && this.interactionHandle is not null)
                {
                    await this.interactionHandle.InvokeVoidAsync("highlightPlacement", occurrenceId.ToString());
                }
            }
            catch (JSDisconnectedException)
            {
                // A disconnected browser cannot display placement feedback.
            }
        }

        /// <summary>Initializes native geometry before attaching browser pointer-lifetime support.</summary>
        /// <returns>Completion of all mount-owned browser registration.</returns>
        private async Task InitializeAsync()
        {
            await base.OnAfterRenderAsync(true);

            if (this.disposed)
            {
                return;
            }

            try
            {
                this.interactionModule = await this.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
                this.interactionHandle = await this.interactionModule.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", this.elementReference);
            }
            catch (JSDisconnectedException)
            {
                // Browser references are unavailable after the circuit disconnects.
            }
        }

        /// <summary>Awaits initial registration before disposing the library reference.</summary>
        /// <returns>Completion of registration and owned library cleanup.</returns>
        private async Task DisposeCoreAsync()
        {
            this.disposed = true;

            try
            {
                await this.initialization;
            }
            finally
            {
                try
                {
                    if (this.interactionHandle is not null)
                    {
                        await this.interactionHandle.InvokeVoidAsync("dispose");
                        await this.interactionHandle.DisposeAsync();
                    }

                    if (this.interactionModule is not null)
                    {
                        await this.interactionModule.DisposeAsync();
                    }
                }
                catch (JSDisconnectedException)
                {
                    // A disconnected circuit has already released browser listeners.
                }
                finally
                {
                    await base.DisposeAsync();
                }
            }
        }
    }
}
