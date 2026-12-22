// ------------------------------------------------------------------------------------------------
// <copyright file="IInviteMemberDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the dialog that invites a person to the organization as an Organization Member. The identity has its own
    /// error, <see cref="IdentityError" />; a refusal of the service about the person, such as an existing member, is kept in
    /// <see cref="IFormDialogViewModel.Errors" /> and shown for the whole dialog.
    /// </summary>
    public interface IInviteMemberDialogViewModel : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the number of days during which an invitation can be accepted.
        /// </summary>
        int InvitationLifetimeDays { get; }

        /// <summary>
        /// Gets or sets the email address or the username of the person to invite.
        /// </summary>
        string Identity { get; set; }

        /// <summary>
        /// Gets or sets the message that goes with the invitation, possibly empty.
        /// </summary>
        string Message { get; set; }

        /// <summary>
        /// Gets the reason why the identity is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        Error? IdentityError { get; }

        /// <summary>
        /// Gets a value indicating whether the invitation can be sent: the identity is valid and no request runs.
        /// </summary>
        bool CanSend { get; }

        /// <summary>
        /// Gets the stream of the invitations sent through the dialog.
        /// </summary>
        IObservable<InvitationSummary> Invited { get; }

        /// <summary>
        /// Gets the command that sends the invitation and closes the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> SendCommand { get; }

        /// <summary>
        /// Gets the command that resets the values and opens the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }
    }
}
