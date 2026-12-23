// ------------------------------------------------------------------------------------------------
// <copyright file="InviteMemberDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.InviteMemberDialog
{
    using System.Reactive.Linq;

    /// <summary>
    /// Shows the dialog that invites a person to the organization as an Organization Member.
    /// </summary>
    public sealed partial class InviteMemberDialog
    {
        /// <summary>
        /// Sends the invitation when Send invitation is clicked.
        /// </summary>
        /// <returns>A task that completes when the answer is shown.</returns>
        private async Task HandleSendClickedAsync()
        {
            await this.ViewModel.SendCommand.Execute();
        }
    }
}
