// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramCompartmentRowViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using Mycelium.Bloom.Model.Diagram;

    /// <summary>Retains occurrence-owned selection for one canonical compartment row.</summary>
    public sealed class DiagramCompartmentRowViewModel : DiagramElementViewModel
    {
        /// <summary>Creates row state owned by its containing diagram occurrence.</summary>
        /// <param name="presentation">The formatted row with its canonical element.</param>
        /// <param name="owner">The tab-owned action authority.</param>
        public DiagramCompartmentRowViewModel(DiagramCompartmentRowPresentation presentation, IDiagramViewModel owner)
            : base(presentation.Element, owner)
        {
        }
    }
}
