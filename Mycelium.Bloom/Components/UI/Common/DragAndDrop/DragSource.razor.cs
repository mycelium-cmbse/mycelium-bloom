// ------------------------------------------------------------------------------------------------
// <copyright file="DragSource.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Common.DragAndDrop
{
    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.DragAndDrop;

    /// <summary>Provides native drag bindings without adding an element to the caller's layout.</summary>
    public partial class DragSource : BloomComponentBase, IDisposable
    {
        /// <summary>The operation-specific payload owned by this mounted source.</summary>
        private DragPayload ownedPayload;

        /// <summary>The last supplied payload, used to detect model-reference replacement.</summary>
        private DragPayload observedPayload;

        /// <summary>Prevents late browser callbacks after source disposal.</summary>
        private bool disposed;

        /// <summary>Gets or sets the required circuit-owned drag session without observing its changes.</summary>
        [Inject]
        private IDragSession DragSession { get; set; }

        /// <summary>Gets or sets the caller's single source-eligibility decision.</summary>
        [Parameter]
        public bool Draggable { get; set; }

        /// <summary>Gets or sets the existing typed application references to drag.</summary>
        [Parameter]
        public DragPayload Payload { get; set; }

        /// <summary>Gets or sets markup that attaches these bindings to its existing element.</summary>
        [Parameter, EditorRequired]
        public RenderFragment<DragSource> ChildContent { get; set; }

        /// <summary>Starts a distinct native operation while preserving canonical payload references.</summary>
        public void Start()
        {
            if (this.disposed || !this.Draggable || this.Payload is null)
            {
                return;
            }

            this.End();
            this.ownedPayload = this.Payload.CreateOperationPayload();
            this.DragSession.Begin(this.ownedPayload);
        }

        /// <summary>Completes only this source's drag, preserving a newer operation owned elsewhere.</summary>
        public void End()
        {
            this.DragSession.End(this.ownedPayload);
            this.ownedPayload = null;
        }

        /// <summary>Invalidates a drag when its source is disabled or its model reference changes.</summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            if (!this.Draggable || !ReferenceEquals(this.observedPayload, this.Payload))
            {
                this.End();
            }

            this.observedPayload = this.Payload;
        }

        /// <summary>Releases this source's session without disposing the circuit-owned service.</summary>
        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Releases managed payload references owned by this mounted source.</summary>
        /// <param name="disposing">Whether managed references are being released.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.disposed = true;
                this.End();
                this.observedPayload = null;
            }
        }
    }
}
