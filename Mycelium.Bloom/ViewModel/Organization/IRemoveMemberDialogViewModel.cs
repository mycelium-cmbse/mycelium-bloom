// ------------------------------------------------------------------------------------------------
// <copyright file="IRemoveMemberDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Describes the confirmation that removes a member from the organization, whose account keeps existing, and publishes the
    /// identifier of that account.
    /// </summary>
    public interface IRemoveMemberDialogViewModel : IMemberDialogViewModel<Guid>
    {
    }
}
