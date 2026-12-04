// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramPlacementResult.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model.Diagram
{
    using Mycelium.Bloom.Model.DragAndDrop;

    /// <summary>Retains the exact graphical occurrence created by a diagram placement operation.</summary>
    /// <param name="IsAccepted">Whether placement succeeded.</param>
    /// <param name="OccurrenceId">The new occurrence identity, or an empty identifier when rejected.</param>
    public sealed record DiagramPlacementResult(bool IsAccepted, Guid OccurrenceId) : DropResult(IsAccepted);
}
