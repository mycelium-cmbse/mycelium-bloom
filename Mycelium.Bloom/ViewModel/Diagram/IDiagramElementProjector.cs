// ------------------------------------------------------------------------------------------------
// <copyright file="IDiagramElementProjector.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using Mycelium.Bloom.Model.Diagram;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>Extends graphical slices through registered notation without changing canonical elements.</summary>
    public interface IDiagramElementProjector
    {
        /// <summary>Checks node notation, diagram-local uniqueness and capacity without creating presentation.</summary>
        /// <param name="projection">The immutable slice whose own node collection defines placement uniqueness.</param>
        /// <param name="element">The borrowed canonical model element.</param>
        /// <returns>Whether the element can be placed once as a node in this projection.</returns>
        bool CanAddElement(DiagramProjection projection, IElement element);

        /// <summary>Explains a contextual placement rejection without creating presentation.</summary>
        /// <param name="projection">The immutable slice defining node placement uniqueness.</param>
        /// <param name="element">The borrowed canonical element, or null when no element is offered.</param>
        /// <returns>The contextual rejection message, or null when no element-specific hint applies.</returns>
        string GetElementDropRejectionReason(DiagramProjection projection, IElement element);

        /// <summary>Adds a first node occurrence and supported existing relationships at a model-space position.</summary>
        /// <param name="projection">The retained immutable slice.</param>
        /// <param name="element">The exact canonical element dropped by the Browser.</param>
        /// <param name="position">The finite model-space drop position.</param>
        /// <param name="occurrenceId">The identity created by this placement, or an empty identity on rejection.</param>
        /// <returns>The extended slice, or null when the element, an existing node or the projection limit prohibits placement.</returns>
        DiagramProjection AddElement(DiagramProjection projection, IElement element, DiagramPoint position, out Guid occurrenceId);
    }
}
