// ------------------------------------------------------------------------------------------------
// <copyright file="ConfirmFormDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.ConfirmFormDialog
{
    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Shows the confirmation of an action on a row, such as archiving a project, bound to any form dialog ViewModel: the
    /// confirmation dialog of Bloom with what the dialog passes as its body, the error of the request, and the confirm button
    /// bound to the submit command and its rule.
    /// </summary>
    public sealed partial class ConfirmFormDialog
    {
        /// <summary>
        /// Gets or sets the description under the title.
        /// </summary>
        [Parameter]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the text of the confirmation button.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string ConfirmText { get; set; }

        /// <summary>
        /// Gets or sets the variant of the dialog, danger for an action that removes something.
        /// </summary>
        [Parameter]
        public ConfirmDialogVariant Variant { get; set; } = ConfirmDialogVariant.Default;

        /// <summary>
        /// Gets or sets the element that takes the focus back when the dialog closes, such as the list the row belongs to, which
        /// stays when the row itself is removed.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }
    }
}
