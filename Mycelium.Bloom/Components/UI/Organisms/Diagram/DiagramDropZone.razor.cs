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
    using System.Globalization;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;

    using Mycelium.Bloom.Components.UI.Common.DragAndDrop;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;

    /// <summary>Adapts a native diagram mount to the shared typed drop lifecycle without adding DOM.</summary>
    public partial class DiagramDropZone : DropZoneBase<ElementDragPayload, DiagramPoint>
    {
        /// <summary>Gets or sets the caller-owned current native renderer.</summary>
        [Parameter, EditorRequired]
        public IDiagramRenderer Renderer { get; set; }

        /// <summary>Gets or sets the existing canvas markup that binds native drop events.</summary>
        [Parameter, EditorRequired]
        public RenderFragment<DiagramDropZone> ChildContent { get; set; }

        /// <summary>Gets or sets the authoritative viewport scale supplied by the diagram owner.</summary>
        [Parameter]
        public double Zoom { get; set; } = 1;

        /// <summary>Gets or sets the target owner's explanatory navigation hint; it never grants permission.</summary>
        [Parameter]
        public string RejectionHint { get; set; }

        /// <summary>Gets feedback only for a current internal element drag that this target cannot accept.</summary>
        public string CurrentDropHint => this.ViewModel.Current is ElementDragPayload && !this.AcceptsCurrent ? this.RejectionHint : null;

        /// <summary>Gets the shared initial occurrence rectangle only while the current payload is accepted.</summary>
        public string PreviewStyle => this.AcceptsCurrent && double.IsFinite(this.Zoom) && this.Zoom > 0
            ? string.Create(CultureInfo.InvariantCulture, $"width:{DiagramLayoutMetrics.DefaultNodeWidth * this.Zoom}px;height:{DiagramLayoutMetrics.DefaultNodeHeight * this.Zoom}px")
            : null;

        /// <summary>Prevents a native gesture from sharing mutation ownership with placement.</summary>
        /// <param name="payload">The current canonical element payload.</param>
        /// <returns>Whether application policy and the native mount permit placement.</returns>
        protected override bool CanAccept(ElementDragPayload payload) => this.Renderer is not null && !this.Renderer.Pointer.IsInteracting && base.CanAccept(payload);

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
