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
