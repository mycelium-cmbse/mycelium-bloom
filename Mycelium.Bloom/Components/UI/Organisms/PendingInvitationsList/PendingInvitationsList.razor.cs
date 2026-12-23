// ------------------------------------------------------------------------------------------------
// <copyright file="PendingInvitationsList.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.PendingInvitationsList
{
    using System.Reactive.Linq;

    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Shows the pending invitations under the members, with the actions to send one again or to cancel it.
    /// </summary>
    public sealed partial class PendingInvitationsList
    {
        /// <summary>
        /// The block that takes the focus back when the cancel confirmation closes, because the row it came from may be gone.
        /// </summary>
        private ElementReference focusReturnTarget;

        /// <summary>
        /// Sends the invitation of a row again.
        /// </summary>
        /// <param name="row">The row of the invitation.</param>
        /// <returns>A task that completes when the result is shown.</returns>
        private async Task HandleResendClickedAsync(InvitationRowViewModel row)
        {
            await this.ViewModel.ResendCommand.Execute(row);
        }

        /// <summary>
        /// Opens the confirmation of the cancellation of the invitation of a row.
        /// </summary>
        /// <param name="row">The row of the invitation.</param>
        /// <returns>A task that completes when the confirmation is open.</returns>
        private async Task HandleCancelClickedAsync(InvitationRowViewModel row)
        {
            await this.ViewModel.AskCancelCommand.Execute(row);
        }

        /// <summary>
        /// Forgets the invitation to cancel when the confirmation closes; the ViewModel ignores it while the cancellation runs.
        /// </summary>
        /// <param name="isOpen">A value indicating whether the confirmation is open.</param>
        private void HandleConfirmationOpenChanged(bool isOpen)
        {
            if (!isOpen)
            {
                this.ViewModel.InvitationToCancel = null;
            }
        }

        /// <summary>
        /// Cancels the invitation of the confirmation.
        /// </summary>
        /// <returns>A task that completes when the result is shown.</returns>
        private async Task HandleCancelConfirmedAsync()
        {
            await this.ViewModel.ConfirmCancelCommand.Execute();
        }
    }
}
