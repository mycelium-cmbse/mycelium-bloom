// ------------------------------------------------------------------------------------------------
// <copyright file="DragPayload.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model.DragAndDrop
{
    /// <summary>Identifies circuit-local drag data without serializing application objects.</summary>
    public abstract record DragPayload
    {
        /// <summary>Creates a distinct drag operation while preserving the concrete payload's borrowed references.</summary>
        /// <returns>A shallow copy with the same concrete type and a new reference identity.</returns>
        internal DragPayload CreateOperationPayload() => this with { };
    }
}
