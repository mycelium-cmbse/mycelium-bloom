// ------------------------------------------------------------------------------------------------
// <copyright file="StartPageFrame.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Layout
{
    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Shows a card of the start page in the middle of an empty page, under the brand and above the product footer. The start
    /// page and the gate that opens the server of an address share it, so that the user sees the same page while the server
    /// opens after Connect.
    /// </summary>
    public sealed partial class StartPageFrame
    {
        /// <summary>
        /// Gets or sets the card shown between the brand and the footer.
        /// </summary>
        [Parameter]
        public RenderFragment ChildContent { get; set; }
    }
}
