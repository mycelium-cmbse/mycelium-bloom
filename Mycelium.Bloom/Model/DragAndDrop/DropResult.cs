// ------------------------------------------------------------------------------------------------
// <copyright file="DropResult.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model.DragAndDrop
{
    /// <summary>Reports acceptance of an application drop; specific results retain their operation data.</summary>
    /// <param name="IsAccepted">Whether the target accepted the operation.</param>
    public record DropResult(bool IsAccepted);
}
