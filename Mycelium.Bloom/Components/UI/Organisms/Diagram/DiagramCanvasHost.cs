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
        /// <summary>The shared first-render task for native geometry and browser interactions.</summary>
        private Task initialization = Task.CompletedTask;

        /// <summary>The shared asynchronous cleanup operation.</summary>
        private Task disposal;

        /// <summary>Prevents another render from starting after cleanup begins.</summary>
        private bool disposed;

        /// <summary>The browser helper owned by this mounted native canvas.</summary>
        private IJSObjectReference interactionModule;

        /// <summary>The browser listener lifetime owned by this mount.</summary>
        private IJSObjectReference interactionHandle;

        /// <summary>Gets or sets the logger for interrupted canvas interactions.</summary>
        [Inject]
        private ILogger<DiagramCanvasHost> Logger { get; set; }

        /// <summary>Tracks the library's initial bounds query and observer registration.</summary>
        /// <param name="firstRender">Whether this is the initial interactive render.</param>
        /// <returns>Completion of native rendering and optional interaction registration.</returns>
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
                return !this.disposed && this.interactionHandle is not null && await this.interactionHandle.InvokeAsync<bool>("hasFocus");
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
                if (!this.disposed && this.interactionHandle is not null)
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

            if (!this.disposed)
            {
                await this.RegisterInteractionAsync();
            }
        }

        /// <summary>Attaches optional browser interactions without interrupting native canvas rendering on failure.</summary>
        /// <returns>Completion of the browser registration attempt.</returns>
        private async Task RegisterInteractionAsync()
        {
            try
            {
                this.interactionModule = await this.JSRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");

                if (!this.disposed && this.interactionModule is not null)
                {
                    this.interactionHandle = await this.interactionModule.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", this.elementReference);
                }
            }
            catch (JSDisconnectedException exception)
            {
                this.Logger.LogDebug(exception, "The circuit disconnected during diagram interaction registration.");
            }
            catch (OperationCanceledException exception) when (this.disposed)
            {
                this.Logger.LogDebug(exception, "Diagram interaction registration was cancelled during teardown.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not register diagram interactions. The canvas will render without pointer capture or focus tracking.");
            }
        }

        /// <summary>Awaits pending registration before releasing browser and native resources.</summary>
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
                await this.ReleaseInteractionAsync();

                try
                {
                    await base.DisposeAsync();
                }
                catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException)
                {
                    this.Logger.LogDebug(exception, "The browser was unavailable while removing the diagram observer.");
                }
            }
        }

        /// <summary>Releases both browser references even when listener removal fails.</summary>
        /// <returns>Completion of browser cleanup.</returns>
        private async Task ReleaseInteractionAsync()
        {
            try
            {
                await using var module = this.interactionModule;
                await using var handle = this.interactionHandle;

                if (handle is not null)
                {
                    await handle.InvokeVoidAsync("dispose");
                }
            }
            catch (Exception exception) when (exception is JSDisconnectedException or OperationCanceledException or ObjectDisposedException)
            {
                this.Logger.LogDebug(exception, "The browser was unavailable during diagram interaction cleanup.");
            }
            catch (Exception exception)
            {
                this.Logger.LogWarning(exception, "Could not release diagram interaction resources.");
            }
        }
    }
}
