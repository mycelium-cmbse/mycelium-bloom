// ------------------------------------------------------------------------------------------------
// <copyright file="ProductFooter.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.ProductFooter
{
    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.ViewModel.Common;

    /// <summary>
    /// Shows the documentation and support links of the product and the version of the running build, at the bottom of a page.
    /// </summary>
    public sealed partial class ProductFooter : BloomComponentBase
    {
        /// <summary>
        /// Gets or sets the links and version that the footer shows, which do not change while the application runs.
        /// </summary>
        [Inject]
        private IProductFooterViewModel ViewModel { get; set; }
    }
}
