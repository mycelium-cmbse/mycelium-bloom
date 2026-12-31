// ------------------------------------------------------------------------------------------------
// <copyright file="IMembersViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Collections.ObjectModel;
    using System.ComponentModel;

    using DynamicData;

    using ErrorOr;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Holds the state of the members page of an organization: whether it is busy, the errors of its last load and the rows.
    /// The view decides what to show from them and does the searching and the filtering.
    /// </summary>
    public interface IMembersViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether the ViewModel is loading the people.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors that the last load returned, or an empty list when it succeeded.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets every person that the account may see, which a later ViewModel can subscribe to or add to.
        /// </summary>
        ISourceList<MemberRowViewModel> Members { get; }

        /// <summary>
        /// Gets the rows of the members list.
        /// </summary>
        ReadOnlyObservableCollection<MemberRowViewModel> Rows { get; }

        /// <summary>
        /// Gets the pending invitations of the organization, or <see langword="null" /> when the current account may not invite
        /// members.
        /// </summary>
        IPendingInvitationsViewModel Invitations { get; }

        /// <summary>
        /// Gets a value indicating whether the current account may invite members.
        /// </summary>
        bool CanInviteMembers { get; }

        /// <summary>
        /// Gets a value indicating whether the current account may see the Outside Collaborators of the organization.
        /// </summary>
        bool CanViewOutsideCollaborators { get; }

        /// <summary>
        /// Gets the dialog that changes the role of a member, or <see langword="null" /> when the current account may not change
        /// roles.
        /// </summary>
        IChangeMemberRoleDialogViewModel ChangeRole { get; }

        /// <summary>
        /// Gets a value indicating whether the current account may manage the accounts and the access of the members, which gives
        /// it the dialogs that do.
        /// </summary>
        bool CanManageMembers { get; }

        /// <summary>
        /// Gets the confirmation that deactivates or reactivates a member, or <see langword="null" /> when the current account may
        /// not manage members.
        /// </summary>
        IMemberAccessDialogViewModel Access { get; }

        /// <summary>
        /// Gets the confirmation that removes a member from the organization, or <see langword="null" /> when the current account
        /// may not manage members.
        /// </summary>
        IRemoveMemberDialogViewModel Remove { get; }

        /// <summary>
        /// Gets the confirmation that deletes the account of a member, or <see langword="null" /> when the current account may not
        /// manage members.
        /// </summary>
        IDeleteAccountDialogViewModel DeleteAccount { get; }

        /// <summary>
        /// Gets the dialog that creates an account, or <see langword="null" /> when the current account may not manage members.
        /// </summary>
        ICreateAccountDialogViewModel CreateAccount { get; }

        /// <summary>
        /// Gets the dialog that changes the name of an account, or <see langword="null" /> when the current account may not manage
        /// members.
        /// </summary>
        IEditAccountDialogViewModel EditAccount { get; }

        /// <summary>
        /// Gets the request to copy an email address to the clipboard, which the view answers by copying it and telling the user
        /// whether it worked.
        /// </summary>
        Interaction<string, RxVoid> CopyEmail { get; }

        /// <summary>
        /// Gets the command that asks the view to copy the email address of the person of a row.
        /// </summary>
        ReactiveCommand<MemberRowViewModel, RxVoid> CopyEmailCommand { get; }
    }
}
