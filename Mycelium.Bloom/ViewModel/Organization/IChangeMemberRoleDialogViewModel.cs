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

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the dialog that gives a member of the organization another organization role (SSS-OA-ROLE-TBX).
    /// </summary>
    public interface IChangeMemberRoleDialogViewModel : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the row of the member whose role changes, or <see langword="null" /> until the dialog has been opened.
        /// </summary>
        MemberRowViewModel Member { get; }

        /// <summary>
        /// Gets the name of the organization, in which the role holds.
        /// </summary>
        string OrganizationName { get; }

        /// <summary>
        /// Gets or sets the role to give.
        /// </summary>
        OrganizationMembershipRole Role { get; set; }

        /// <summary>
        /// Gets a value indicating whether Save changes is enabled: the role differs from the current one and nothing is sent.
        /// </summary>
        bool CanSave { get; }

        /// <summary>
        /// Gets the members whose role was changed through the dialog, each with the new role.
        /// </summary>
        IObservable<OrganizationMember> RoleChanged { get; }

        /// <summary>
        /// Gets the command that opens the dialog for the member of a row.
        /// </summary>
        ReactiveCommand<MemberRowViewModel, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Gets the command that gives the role and closes the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }
    }
}
