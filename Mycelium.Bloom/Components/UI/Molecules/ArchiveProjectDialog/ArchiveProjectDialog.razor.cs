// ------------------------------------------------------------------------------------------------
// <copyright file="ArchiveProjectDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.ArchiveProjectDialog
{
    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Shows the confirmation that archives a project.
    /// </summary>
    public sealed partial class ArchiveProjectDialog
    {
        /// <summary>
        /// Gets or sets the element that takes the focus back when the dialog closes, since the row that opened it may be gone.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }
    }
}
