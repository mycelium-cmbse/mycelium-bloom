// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramDropZoneViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using System.Globalization;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.ViewModel.DragAndDrop;

    /// <summary>Owns one diagram mount's derived placement hint and scaled preview.</summary>
    public sealed class DiagramDropZoneViewModel : DropZoneViewModel<ElementDragPayload>
    {
        /// <summary>The borrowed diagram supplying its authoritative presentation state.</summary>
        private readonly IDiagramViewModel diagram;

        /// <summary>Creates independent mount presentation borrowing the canonical circuit session and diagram.</summary>
        /// <param name="session">The required circuit session.</param>
        /// <param name="target">The authoritative diagram target, whose lifetime is not transferred.</param>
        public DiagramDropZoneViewModel(IDragSession session, IDiagramViewModel target) : base(session, target)
        {
            this.diagram = target;
            this.Initialize();
        }

        /// <summary>Projects the existing diagram geometry and optional authoritative tool hint.</summary>
        /// <param name="accepted">Whether this mount accepts the current operation.</param>
        /// <returns>The preview and hint for this exact diagram.</returns>
        protected override Presentation CreatePresentation(bool accepted)
        {
            var zoom = this.diagram.Viewport.Zoom;
            var preview = accepted && double.IsFinite(zoom) && zoom > 0
                ? string.Create(CultureInfo.InvariantCulture, $"width:{DiagramLayoutMetrics.DefaultNodeWidth * zoom}px;height:{DiagramLayoutMetrics.DefaultNodeHeight * zoom}px")
                : null;
            return new Presentation(accepted, accepted ? null : this.diagram.ElementDropRejectionReason, preview);
        }
    }
}
