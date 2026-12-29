// ------------------------------------------------------------------------------------------------
// <copyright file="IGeneralViewProjector.cs" company="Starion Group S.A.">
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

    /// <summary>Projects canonical model slices independently of workspace composition.</summary>
    public interface IGeneralViewProjector : IDiagramElementProjector
    {
        /// <summary>Projects the loaded model's canonical owned subtree and explicit member references within the configured limit.</summary>
        /// <param name="root">The loaded canonical model root, or null.</param>
        /// <returns>The bounded read-only projection.</returns>
        DiagramProjection CreateForRoot(IElement root);

        /// <summary>Creates a compact initial overview of the loaded model, prioritizing packages and definitions.</summary>
        /// <param name="roots">The canonical workspace roots.</param>
        /// <returns>The simplified canonical projection with its initial balanced layout.</returns>
        DiagramProjection CreateOverviewForRoots(IReadOnlyList<IElement> roots);

        /// <summary>Creates the bounded expanded model preview with wider initial spacing.</summary>
        /// <param name="roots">The canonical workspace roots.</param>
        /// <returns>The expanded canonical projection with its initial balanced layout.</returns>
        DiagramProjection CreateFullForRoots(IReadOnlyList<IElement> roots);

        /// <summary>Projects an explicit bounded canonical slice.</summary>
        /// <param name="elements">The canonical elements requested by the caller.</param>
        /// <param name="name">The optional frame name.</param>
        /// <param name="omitted">Whether content is already known to be omitted.</param>
        /// <returns>The immutable graphical projection.</returns>
        DiagramProjection Create(IEnumerable<IElement> elements, string name = null, bool omitted = false);

        /// <summary>Projects one canonical element using the most specific registered factory.</summary>
        /// <param name="element">The canonical element.</param>
        /// <param name="index">The initial grid position.</param>
        /// <param name="source">The optional canonical reference site.</param>
        /// <returns>The typed node presentation.</returns>
        DiagramNodePresentation Node(IElement element, int index = 0, IElement source = null);
    }
}
