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
    using System.Reactive.Linq;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.ViewModel.DragAndDrop;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    /// <summary>Owns one diagram mount's derived rejection reason and scaled preview geometry.</summary>
    public sealed class DiagramDropZoneViewModel : DropZoneViewModel<ElementDragPayload, DiagramPoint, DiagramPlacementResult, IDiagramViewModel>
    {
        /// <summary>Publishes meaningful authoritative rejection reasons.</summary>
        private readonly ObservableAsPropertyHelper<string> currentDropHint;

        /// <summary>Publishes meaningful scaled preview dimensions.</summary>
        private readonly ObservableAsPropertyHelper<DiagramSize> previewSize;

        /// <summary>Gets the optional rejection reason for the current internal drag.</summary>
        public string CurrentDropHint => this.currentDropHint.Value;

        /// <summary>Gets the scaled preview size, or null when placement is unavailable.</summary>
        public DiagramSize PreviewSize => this.previewSize.Value;

        /// <summary>Creates independent mount presentation borrowing the canonical session and diagram.</summary>
        /// <param name="session">The required circuit session.</param>
        /// <param name="target">The authoritative diagram target, whose lifetime is not transferred.</param>
        public DiagramDropZoneViewModel(IDragSession session, IDiagramViewModel target) : base(session, target)
        {
            this.currentDropHint = this.PresentationChanges.Select(_ => this.CurrentPayload is not null && !this.AcceptsCurrent
                    ? this.Target.GetElementDropRejectionReason(this.CurrentPayload) : null)
                .ToProperty(this, value => value.CurrentDropHint, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.currentDropHint);
            this.previewSize = this.PresentationChanges.Select(_ => this.CreatePreviewSize()).DistinctUntilChanged()
                .ToProperty(this, value => value.PreviewSize, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.previewSize);
        }

        /// <summary>Derives current preview dimensions from acceptance and authoritative viewport scale.</summary>
        /// <returns>The scaled node dimensions, or null for a rejected or invalid native target.</returns>
        private DiagramSize CreatePreviewSize()
        {
            var zoom = this.Target.Viewport.Zoom;
            return this.AcceptsCurrent && double.IsFinite(zoom) && zoom > 0
                ? new DiagramSize(DiagramLayoutMetrics.DefaultNodeWidth * zoom, DiagramLayoutMetrics.DefaultNodeHeight * zoom)
                : null;
        }
    }
}
