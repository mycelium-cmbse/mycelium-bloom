// ------------------------------------------------------------------------------------------------
// <copyright file="MemberDialogFactories.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Holds the factories of the dialogs of the members page, each called only for an account that may use the dialog.
    /// </summary>
    /// <param name="ChangeRole">Creates the dialog that changes the role of a member.</param>
    /// <param name="Access">Creates the confirmation that deactivates or reactivates a member.</param>
    /// <param name="Remove">Creates the confirmation that removes a member from the organization.</param>
    /// <param name="DeleteAccount">Creates the confirmation that deletes the account of a member.</param>
    /// <param name="CreateAccount">Creates the dialog that creates an account.</param>
    /// <param name="EditAccount">Creates the dialog that changes the name of an account.</param>
    public sealed record MemberDialogFactories(Func<IChangeMemberRoleDialogViewModel> ChangeRole, Func<IMemberAccessDialogViewModel> Access, Func<IRemoveMemberDialogViewModel> Remove, Func<IDeleteAccountDialogViewModel> DeleteAccount, Func<ICreateAccountDialogViewModel> CreateAccount, Func<IEditAccountDialogViewModel> EditAccount);
}
