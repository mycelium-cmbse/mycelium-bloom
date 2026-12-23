// ------------------------------------------------------------------------------------------------
// <copyright file="ConfirmationDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.ConfirmationDialog
{
    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Asks the user to confirm an action, built on the Blueprint alert dialog. When a confirmation phrase is given,
    /// the confirm button stays disabled until the user types it exactly, as the type-to-confirm dialogs of the design ask.
    /// </summary>
    /// <remarks>
    /// The dialog stays open on confirm: the owner closes it once the action has succeeded, so a refusal can be shown in place.
    /// </remarks>
    public sealed partial class ConfirmationDialog
    {
        /// <summary>
        /// The id of the field that receives the confirmation phrase.
        /// </summary>
        private readonly string phraseFieldId = CreateGeneratedId("mb-confirmation-phrase");

        /// <summary>
        /// The text the user typed in the confirmation field.
        /// </summary>
        private string typedPhrase = string.Empty;

        /// <summary>
        /// Whether the dialog was open at the previous parameters, which tells when it has just closed.
        /// </summary>
        private bool wasOpen;

        /// <summary>
        /// Whether the next render gives the focus back to <see cref="FocusReturnTarget" />.
        /// </summary>
        private bool returnFocus;

        /// <summary>
        /// Gets or sets a value indicating whether the dialog is open.
        /// </summary>
        [Parameter]
        public bool IsOpen { get; set; }

        /// <summary>
        /// Gets or sets the callback invoked when the dialog opens or closes.
        /// </summary>
        [Parameter]
        public EventCallback<bool> IsOpenChanged { get; set; }

        /// <summary>
        /// Gets or sets the element that receives the focus when the dialog closes, a stable one since the element that opened
        /// the dialog may be gone.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }

        /// <summary>
        /// Gets or sets the title of the dialog.
        /// </summary>
        [Parameter]
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the description shown under the title.
        /// </summary>
        [Parameter]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the content shown between the description and the buttons, such as the impact of the action.
        /// </summary>
        [Parameter]
        public RenderFragment BodyContent { get; set; }

        /// <summary>
        /// Gets or sets the phrase the user must type before confirming; empty means no typed confirmation.
        /// </summary>
        [Parameter]
        public string ConfirmationPhrase { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the label of the confirmation field.
        /// </summary>
        [Parameter]
        public string ConfirmationFieldLabel { get; set; } = "Type the name to confirm";

        /// <summary>
        /// Gets or sets the label of the confirm button.
        /// </summary>
        [Parameter]
        public string ConfirmText { get; set; } = "Confirm";

        /// <summary>
        /// Gets or sets the label of the cancel button.
        /// </summary>
        [Parameter]
        public string CancelText { get; set; } = "Cancel";

        /// <summary>
        /// Gets or sets the variant of the confirm button, destructive for an action that cannot be undone.
        /// </summary>
        [Parameter]
        public BlazorBlueprint.Components.ButtonVariant ConfirmVariant { get; set; } = BlazorBlueprint.Components.ButtonVariant.Default;

        /// <summary>
        /// Gets or sets a value indicating whether the confirmed action is running.
        /// </summary>
        [Parameter]
        public bool IsConfirming { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the confirmed action may run at all, such as a deletion that a policy does not
        /// block; the typed phrase is asked on top of it.
        /// </summary>
        [Parameter]
        public bool CanProceed { get; set; } = true;

        /// <summary>
        /// Gets or sets the callback invoked when the user confirms.
        /// </summary>
        [Parameter]
        public EventCallback Confirmed { get; set; }

        /// <summary>
        /// Gets a value indicating whether a typed confirmation is asked.
        /// </summary>
        private bool RequiresPhrase => !string.IsNullOrEmpty(this.ConfirmationPhrase);

        /// <summary>
        /// Gets a value indicating whether the confirm button is enabled.
        /// </summary>
        private bool CanConfirm => this.CanProceed && !this.IsConfirming && (!this.RequiresPhrase || string.Equals(this.typedPhrase, this.ConfirmationPhrase, StringComparison.Ordinal));

        /// <inheritdoc />
        protected override void OnParametersSet()
        {
            if (!this.IsOpen)
            {
                this.typedPhrase = string.Empty;
                this.returnFocus = this.wasOpen;
            }

            this.wasOpen = this.IsOpen;
        }

        /// <inheritdoc />
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (this.returnFocus && this.FocusReturnTarget is { } target)
            {
                this.returnFocus = false;
                await target.FocusAsync();
            }
        }

        /// <summary>
        /// Forwards an open or close request of the alert dialog, such as the Escape key.
        /// </summary>
        /// <param name="isOpen">Whether the dialog is open.</param>
        /// <returns>A task that completes when the owner has been told.</returns>
        private Task HandleOpenChangedAsync(bool isOpen)
        {
            return this.IsConfirming ? Task.CompletedTask : this.IsOpenChanged.InvokeAsync(isOpen);
        }

        /// <summary>
        /// Closes the dialog without confirming.
        /// </summary>
        /// <returns>A task that completes when the owner has been told.</returns>
        private Task HandleCancelAsync()
        {
            return this.IsOpenChanged.InvokeAsync(false);
        }
    }
}
