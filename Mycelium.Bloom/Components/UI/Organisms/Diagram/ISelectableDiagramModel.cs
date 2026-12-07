// ------------------------------------------------------------------------------------------------
// <copyright file="ISelectableDiagramModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.Diagram
{
    using Mycelium.Bloom.ViewModel.Diagram;

    /// <summary>Exposes the canonical selection presentation borrowed by a native diagram hit model.</summary>
    public interface ISelectableDiagramModel
    {
        /// <summary>Gets the occurrence-owned presentation represented by this native model.</summary>
        DiagramElementViewModel ViewModel { get; }
    }
}
