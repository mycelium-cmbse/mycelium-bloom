// ------------------------------------------------------------------------------------------------
// <copyright file="IDragSession.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.DragAndDrop
{
    using System.ComponentModel;

    using Mycelium.Bloom.Model.DragAndDrop;

    /// <summary>Owns the active typed drag for one Blazor circuit.</summary>
    public interface IDragSession : INotifyPropertyChanged
    {
        /// <summary>Gets the current payload, or null while no drag is active.</summary>
        DragPayload Current { get; }

        /// <summary>Begins a native drag using an operation-specific payload instance.</summary>
        /// <param name="payload">The typed payload borrowing its existing application references.</param>
        void Begin(DragPayload payload);

        /// <summary>Clears the active payload when the owning circuit ends its session.</summary>
        void End();

        /// <summary>Ends a drag only if its exact payload is still current.</summary>
        /// <param name="payload">The payload owned by the completing or cancelled source.</param>
        /// <returns>Whether this operation ended the current drag.</returns>
        bool End(DragPayload payload);
    }
}
