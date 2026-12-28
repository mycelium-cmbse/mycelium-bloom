// ------------------------------------------------------------------------------------------------
// <copyright file="IChangeMemberRoleDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Describes the dialog that gives an Organization Administrator or an Organization Member the other organization role
    /// (SSS-OA-ROLE-TBX). It never acts on the Owner, whose ownership moves only by a transfer.
    /// </summary>
    public interface IChangeMemberRoleDialogViewModel : IFormDialogViewModel<MemberRowViewModel, OrganizationMember>
    {
        /// <summary>
        /// Gets the name of the organization, in which the role holds.
        /// </summary>
        string OrganizationName { get; }

        /// <summary>
        /// Gets or sets the role to give.
        /// </summary>
        OrganizationMembershipRole Role { get; set; }
    }
}
