// ------------------------------------------------------------------------------------------------
// <copyright file="ChangeMemberRoleDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.ChangeMemberRoleDialog
{
    using System.Reactive.Linq;

    using Mycelium.Bloom.Components.UI.Molecules.RadioCardGroup;

    /// <summary>
    /// Shows the dialog that gives a member of the organization another organization role.
    /// </summary>
    public sealed partial class ChangeMemberRoleDialog
    {
        /// <summary>
        /// The two organization roles, with what each one allows.
        /// </summary>
        private static readonly RadioCardOption<OrganizationMembershipRole>[] RoleOptions =
        [
            new(OrganizationMembershipRole.Administrator, "Organization Administrator", "Manages members, roles and organization settings. No implicit access to project content."),
            new(OrganizationMembershipRole.Member, "Organization Member", "Collaborates on projects they are granted access to, and can create new projects.")
        ];

        /// <summary>
        /// Gives the role when Save changes is clicked.
        /// </summary>
        /// <returns>A task that completes when the answer is shown.</returns>
        private async Task HandleSaveClickedAsync()
        {
            await this.ViewModel.SaveCommand.Execute();
        }
    }
}
