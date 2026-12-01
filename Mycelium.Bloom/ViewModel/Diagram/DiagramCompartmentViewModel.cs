// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramCompartmentViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using System.Collections.Immutable;

    using Mycelium.Bloom.Model.Diagram;

    /// <summary>Publishes one coherent compartment with immutable notation and occurrence-owned selection state.</summary>
    /// <param name="Title">The compartment heading.</param>
    /// <param name="Rows">Every formatted row, including plain text.</param>
    /// <param name="IsTruncated">Whether additional members are omitted.</param>
    /// <param name="GraphicalView">The optional nested graphical content.</param>
    public sealed record DiagramCompartmentViewModel(string Title, ImmutableArray<DiagramCompartmentViewModel.Row> Rows,
        bool IsTruncated = false, DiagramProjection GraphicalView = null)
    {
        /// <summary>Binds immutable formatted text to optional canonical selection state without a parallel row collection.</summary>
        /// <param name="Presentation">The formatted text and original canonical reference.</param>
        /// <param name="Selection">Occurrence-owned selection state, absent for plain text.</param>
        public sealed record Row(DiagramCompartmentRowPresentation Presentation, DiagramCompartmentRowViewModel Selection = null);
    }
}
