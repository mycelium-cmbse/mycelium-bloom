// ------------------------------------------------------------------------------------------------
// <copyright file="MemberRights.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Tells the rows of the members list what the current account may do, so that each row derives its own entries.
    /// </summary>
    /// <param name="CanChangeRoles">A value indicating whether the account may change the roles of the members.</param>
    /// <param name="CanManageMembers">A value indicating whether the account may manage the accounts and the access of the members.</param>
    /// <param name="CurrentAccountId">The identifier of the current account, whose own access is never managed from its row.</param>
    public sealed record MemberRights(bool CanChangeRoles = false, bool CanManageMembers = false, Guid? CurrentAccountId = null);
}
