// ------------------------------------------------------------------------------------------------
// <copyright file="ICancelInvitationDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Describes the confirmation that cancels the pending invitation of a row and publishes the identifier of the cancelled
    /// invitation.
    /// </summary>
    public interface ICancelInvitationDialogViewModel : IFormDialogViewModel<InvitationRowViewModel, Guid>
    {
    }
}
