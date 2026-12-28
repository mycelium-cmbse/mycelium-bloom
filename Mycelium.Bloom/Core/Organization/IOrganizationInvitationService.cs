// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationInvitationService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Model;

    /// <summary>
    /// Provides the invitations of an organization. Every answer is an <see cref="ErrorOr{TValue}" />: an unknown organization
    /// is a typed error, never an exception.
    /// </summary>
    /// <remarks>
    /// Shaped for the Fabric API: every method is asynchronous and cancellable, and the answer carries no view concern. The list
    /// is not paged, because paging belongs to the view. The placeholder never refuses with
    /// <see cref="ErrorCodes.Forbidden" />: who may invite, resend or cancel is the rule of a later issue, enforced by Fabric.
    /// </remarks>
    public interface IOrganizationInvitationService
    {
        /// <summary>
        /// Gets the invitations of an organization that are waiting for an answer and have not expired, the most recently sent
        /// first.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The pending invitations, or the error that tells why they cannot be returned.</returns>
        Task<ErrorOr<IReadOnlyList<InvitationSummary>>> GetPendingInvitationsAsync(Guid organizationId, CancellationToken cancellationToken);

        /// <summary>
        /// Invites a person to join an organization as an Organization Member (SSS-FB-AUTH-L0Z).
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The identity of the person and the personal message.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The pending invitation, or a refusal: <see cref="ErrorCodes.Conflict" /> when the person is already a member or already
        /// invited and <see cref="ErrorCodes.Validation" /> when the identity is not valid, both with the metadata
        /// <see cref="ErrorCodes.FieldKey" /> set to <see cref="ErrorFields.Identity" /> so that the dialog shows them on the identity
        /// field; <see cref="ErrorCodes.NotFound" /> or <see cref="ErrorCodes.Forbidden" /> when the organization does not exist or
        /// the account may not invite, and <see cref="ErrorCodes.Unavailable" />, which the dialog shows for the whole dialog.
        /// </returns>
        Task<ErrorOr<InvitationSummary>> InviteMemberAsync(Guid organizationId, InviteMemberRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Sends a pending invitation again, which renews its expiry.
        /// </summary>
        /// <param name="invitationId">The identifier of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The renewed invitation, or a refusal: <see cref="ErrorCodes.NotFound" />
        /// when it is unknown or no longer pending, <see cref="ErrorCodes.Forbidden" />
        /// and <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<InvitationSummary>> ResendInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

        /// <summary>
        /// Cancels a pending invitation, after which its link stops working.
        /// </summary>
        /// <param name="invitationId">The identifier of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The identifier of the cancelled invitation, or a refusal:
        /// <see cref="ErrorCodes.NotFound" /> when it is unknown or no longer pending,
        /// <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<Guid>> CancelInvitationAsync(Guid invitationId, CancellationToken cancellationToken);
    }
}
