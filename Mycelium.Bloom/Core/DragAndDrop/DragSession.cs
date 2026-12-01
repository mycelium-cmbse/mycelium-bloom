// ------------------------------------------------------------------------------------------------
// <copyright file="DragSession.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.DragAndDrop
{
    using Mycelium.Bloom.Model.DragAndDrop;

    using ReactiveUI;

    /// <summary>Retains one active drag and its borrowed references for a Blazor circuit.</summary>
    public sealed class DragSession : ReactiveObject, IDragSession, IDisposable
    {
        /// <summary>Prevents a disposed circuit from starting another drag.</summary>
        private bool disposed;

        /// <summary>Gets the active payload, or null when the circuit is not dragging.</summary>
        public DragPayload Current
        {
            get;
            private set
            {
                if (ReferenceEquals(field, value))
                {
                    return;
                }

                this.RaisePropertyChanging(nameof(this.Current));
                field = value;
                this.RaisePropertyChanged(nameof(this.Current));
            }
        }

        /// <summary>Starts a drag without cloning or serializing its semantic objects.</summary>
        /// <param name="payload">The operation-specific typed payload.</param>
        /// <exception cref="ArgumentNullException">The payload is null.</exception>
        /// <exception cref="ObjectDisposedException">The circuit session has ended.</exception>
        public void Begin(DragPayload payload)
        {
            ObjectDisposedException.ThrowIf(this.disposed, this);
            ArgumentNullException.ThrowIfNull(payload);
            this.Current = payload;
        }

        /// <summary>Releases the current payload without disposing caller-owned objects.</summary>
        public void End() => this.Current = null;

        /// <summary>Releases the payload only while it belongs to the completing source.</summary>
        /// <param name="payload">The exact operation-specific payload.</param>
        /// <returns>Whether the active drag was ended.</returns>
        public bool End(DragPayload payload)
        {
            if (payload is null || !ReferenceEquals(this.Current, payload))
            {
                return false;
            }

            this.End();
            return true;
        }

        /// <summary>Releases canonical references when the owning circuit is disposed.</summary>
        public void Dispose()
        {
            this.disposed = true;
            this.End();
        }
    }
}
