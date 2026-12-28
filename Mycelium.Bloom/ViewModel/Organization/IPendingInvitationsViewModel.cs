// ------------------------------------------------------------------------------------------------
// <copyright file="IPendingInvitationsViewModel.cs" company="Starion Group S.A.">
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
    /// Holds the state of the pending invitations of an organization: whether it is busy, the errors of its load, the rows,
    /// the invite dialog, the resend with its refusals and the cancel confirmation. The view shows the empty state when it is
    /// not busy and has no row.
    /// </summary>
    public interface IPendingInvitationsViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether the ViewModel is loading the invitations.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors that the load returned, or an empty list when it succeeded.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the rows of the pending invitations, the most recently sent first.
        /// </summary>
        ReadOnlyObservableCollection<InvitationRowViewModel> Rows { get; }

        /// <summary>
        /// Gets the pending invitations, which the dialog that invites a member can add to, so that an invitation sent joins the
        /// list without a new request.
        /// </summary>
        ISourceList<InvitationRowViewModel> Invitations { get; }

        /// <summary>
        /// Gets the dialog that invites a member.
        /// </summary>
        IInviteMemberDialogViewModel Invite { get; }

        /// <summary>
        /// Gets the confirmation that cancels an invitation.
        /// </summary>
        ICancelInvitationDialogViewModel Cancel { get; }

        /// <summary>
        /// Gets the identifier of the invitation that is being sent again, or <see langword="null" /> when no invitation is resent.
        /// </summary>
        Guid? ResendingInvitationId { get; }

        /// <summary>
        /// Gets a value indicating whether a resend or a cancellation can start, which is false while one of them runs.
        /// </summary>
        bool CanAct { get; }

        /// <summary>
        /// Gets why the invitation that was sent again failed, by identifier of the invitation, or an empty dictionary.
        /// </summary>
        IReadOnlyDictionary<Guid, Error> ResendErrors { get; }

        /// <summary>
        /// Gets the command that sends an invitation again with a new expiry.
        /// </summary>
        ReactiveCommand<InvitationRowViewModel, RxVoid> ResendCommand { get; }

        /// <summary>
        /// Gets the command that opens the confirmation that cancels an invitation.
        /// </summary>
        ReactiveCommand<InvitationRowViewModel, RxVoid> AskCancelCommand { get; }
    }
}
