// ------------------------------------------------------------------------------------------------
// <copyright file="ElementDragPayload.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model.DragAndDrop
{
    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>Borrows the canonical model element for one native drag.</summary>
    /// <param name="Element">The existing SDK object; ownership is not transferred.</param>
    public sealed record ElementDragPayload(IElement Element) : DragPayload;
}
