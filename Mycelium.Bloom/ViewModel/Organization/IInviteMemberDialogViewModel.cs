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

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes the dialog that invites a person to the organization as an Organization Member. The identity has its own
    /// error, <see cref="IdentityError" />: the check of what is typed, or the refusal of the service about the person, such as
    /// an existing member or a person already invited, which the service ties to the identity field.
    /// </summary>
    public interface IInviteMemberDialogViewModel : IFormDialogViewModel<InvitationSummary>
    {
        /// <summary>
        /// Gets the number of days during which an invitation can be accepted, from the organization settings, or
        /// <see langword="null" /> while they are read or when they could not be read.
        /// </summary>
        int? InvitationLifetimeDays { get; }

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
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }
    }
}
