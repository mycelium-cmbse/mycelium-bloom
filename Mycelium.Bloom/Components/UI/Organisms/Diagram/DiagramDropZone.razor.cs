// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramDropZone.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.Diagram
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;

    using Mycelium.Bloom.Components.UI.Common.DragAndDrop;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.DragAndDrop;

    /// <summary>Adapts a native diagram mount to the shared typed drop lifecycle without adding DOM.</summary>
    public partial class DiagramDropZone : DropZoneBase<ElementDragPayload, DiagramPoint>
    {
        /// <summary>The native event owner currently attached to this component.</summary>
        private IDiagramRenderer observedRenderer;

        /// <summary>Gets or sets the required factory for caller-owned mount presentation.</summary>
        [Inject]
        private Func<IDiagramViewModel, DiagramDropZoneViewModel> CreateDropZone { get; set; }

        /// <summary>Gets or sets the authoritative diagram target borrowed by this mount.</summary>
        [Parameter, EditorRequired]
        public IDiagramViewModel Target { get; set; }

        /// <summary>Gets or sets the caller-owned current native renderer.</summary>
        [Parameter, EditorRequired]
        public IDiagramRenderer Renderer { get; set; }

        /// <summary>Gets or sets the existing canvas markup that binds native drop events.</summary>
        [Parameter, EditorRequired]
        public RenderFragment<DiagramDropZone> ChildContent { get; set; }

        /// <summary>Gets or sets presentation feedback receiving only the exact accepted occurrence identity.</summary>
        [Parameter]
        public EventCallback<Guid> DropAccepted { get; set; }

        /// <summary>Gets the existing typed target without a second owner.</summary>
        protected override IDropTarget<ElementDragPayload, DiagramPoint> DropTarget => this.Target;

        /// <summary>Gets native mount availability independently of the application's placement policy.</summary>
        protected override bool IsNativeAvailable => this.Renderer is not null && !this.Renderer.Pointer.IsInteracting;

        /// <summary>Creates one independently disposable presentation through the registered factory.</summary>
        /// <returns>The presentation owned by this mounted target.</returns>
        protected override DropZoneViewModel<ElementDragPayload> CreateViewModel() => this.CreateDropZone(this.Target);

        /// <summary>Forwards the diagram's explicit successful placement identity without inspecting the projection.</summary>
        /// <param name="result">The accepted application result returned by this diagram.</param>
        /// <returns>Completion of the existing occurrence feedback callback.</returns>
        /// <exception cref="InvalidOperationException">Thrown when a diagram returns a result without placement identity.</exception>
        protected override Task NotifyAcceptedAsync(DropResult result) => result is DiagramPlacementResult placement
            ? this.DropAccepted.InvokeAsync(placement.OccurrenceId)
            : throw new InvalidOperationException("A diagram drop must return its placement result.");

        /// <summary>Forwards native gesture availability without a separate rendering subscription.</summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            if (!ReferenceEquals(this.observedRenderer, this.Renderer))
            {
                if (this.observedRenderer is not null)
                {
                    this.observedRenderer.Pointer.Changed -= this.NativeOwnershipChanged;
                }

                this.observedRenderer = this.Renderer;

                if (this.observedRenderer is not null)
                {
                    this.observedRenderer.Pointer.Changed += this.NativeOwnershipChanged;
                }
            }
        }

        /// <summary>Reports the current native gesture boundary to the mount-owned presentation.</summary>
        private void NativeOwnershipChanged()
        {
            if (this.observedRenderer is not null)
            {
                this.ViewModel.SetNativeAvailability(this.IsNativeAvailable);
            }
        }

        /// <summary>Detaches native events before disposing this mounted presentation.</summary>
        /// <param name="disposing">Whether managed observations are being released.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && this.observedRenderer is not null)
            {
                this.observedRenderer.Pointer.Changed -= this.NativeOwnershipChanged;
                this.observedRenderer = null;
            }

            base.Dispose(disposing);
        }

        /// <summary>Uses the native diagram's client-to-model conversion at the release point.</summary>
        /// <param name="args">The unrounded native release coordinates.</param>
        /// <returns>The model-space location, or a non-finite point before native geometry is available.</returns>
        protected override ValueTask<DiagramPoint> ResolveLocation(DragEventArgs args)
        {
            if (this.Renderer.Diagram.Container is null)
            {
                return ValueTask.FromResult(new DiagramPoint(double.NaN, double.NaN));
            }

            var point = this.Renderer.Diagram.GetRelativeMousePoint(args.ClientX, args.ClientY);
            return ValueTask.FromResult(new DiagramPoint(point.X, point.Y));
        }
    }
}
