// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.FormDialog
{
    using Microsoft.AspNetCore.Components;

    using BlueprintButtonVariant = BlazorBlueprint.Components.ButtonVariant;

    /// <summary>
    /// Shows a dialog that sends a form, bound to any form dialog ViewModel: its title and description, the fields that the
    /// dialog passes, the error of the whole dialog, and Cancel and the submit button bound to the commands of the ViewModel.
    /// </summary>
    public sealed partial class FormDialog
    {
        /// <summary>
        /// Gets or sets the description under the title, or <see langword="null" /> for none.
        /// </summary>
        [Parameter]
        public RenderFragment Description { get; set; }

        /// <summary>
        /// Gets or sets the text of the submit button.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string SubmitText { get; set; }

        /// <summary>
        /// Gets or sets the variant of the submit button, destructive for an action that removes something.
        /// </summary>
        [Parameter]
        public BlueprintButtonVariant SubmitVariant { get; set; } = BlueprintButtonVariant.Default;

        /// <summary>
        /// Closes the dialog when Cancel is clicked.
        /// </summary>
        /// <returns>A task that completes when the dialog is closed.</returns>
        private Task HandleCancelClickedAsync() => this.HandleOpenChangedAsync(false);
    }
}
