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
    using BlazorBlueprint.Primitives.Services;

    using Microsoft.AspNetCore.Components;

    using BlueprintButtonVariant = BlazorBlueprint.Components.ButtonVariant;

    /// <summary>
    /// Shows a dialog that sends a form, bound to any form dialog ViewModel: its title and description, the fields that the
    /// dialog passes, the error of the whole dialog, and Cancel and the submit button bound to the commands of the ViewModel.
    /// </summary>
    public sealed partial class FormDialog
    {
        /// <summary>
        /// Whether the last render showed the dialog open.
        /// </summary>
        private bool wasOpen;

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
        /// Gets or sets the service that gives the focus back.
        /// </summary>
        [Inject]
        private IFocusManager FocusManager { get; set; }

        /// <summary>
        /// Gives the focus back once the closed dialog has rendered.
        /// </summary>
        /// <param name="firstRender">Whether this is the first render.</param>
        /// <returns>A task that completes when the focus is given back.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);
            var hasClosed = this.wasOpen && !this.ViewModel.IsOpen;
            this.wasOpen = this.ViewModel.IsOpen;

            if (hasClosed && this.FocusReturnTarget is { } target)
            {
                await this.FocusManager.RestoreFocus(target);
            }
        }

        /// <summary>
        /// Closes the dialog when Cancel is clicked.
        /// </summary>
        /// <returns>A task that completes when the dialog is closed.</returns>
        private Task HandleCancelClickedAsync() => this.HandleOpenChangedAsync(false);
    }
}
