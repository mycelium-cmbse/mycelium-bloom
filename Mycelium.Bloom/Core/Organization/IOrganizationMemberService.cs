// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationMemberService.cs" company="Starion Group S.A.">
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
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Provides the people of an organization as the users of the SDK, linked to the organization and to its projects by the
    /// relationships of the SDK (an <c>OrganizationMember</c> for a member, a <c>ProjectMember</c> for an Outside Collaborator),
    /// changes the role and the access of a member, and creates, renames and deletes their account. Every answer is an
    /// <see cref="ErrorOr{TValue}" />: an unknown organization or an account that may not see its people is a typed error, never
    /// an exception. Counting the people and narrowing them is done by whoever shows them.
    /// </summary>
    /// <remarks>
    /// Shaped for the Fabric API: the methods are asynchronous and cancellable, and the answers carry no view concern. The
    /// list is not paged, because paging belongs to the view. The real service applies the rights of the caller itself: an
    /// Outside Collaborator is never returned to an account that may not see them.
    /// </remarks>
    public interface IOrganizationMemberService
    {
        /// <summary>
        /// Gets the people of an organization. An Outside Collaborator is returned only to an account that may see them.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The people, or the error that tells why they cannot be returned.</returns>
        Task<ErrorOr<IReadOnlyList<User>>> GetMembersAsync(Guid organizationId, CancellationToken cancellationToken);

        /// <summary>
        /// Gives an Organization Administrator or Organization Member role to a member of an organization, at once, with no
        /// acceptance by the member (SSS-OA-ROLE-TBX). An Outside Collaborator holds no organization role.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="role">The new role.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The membership with the new role, or an error: <see cref="ErrorCodes.Conflict" /> when the organization would be left
        /// without an Organization Administrator, <see cref="ErrorCodes.NotFound" /> when the organization or the member does not
        /// exist, <see cref="ErrorCodes.Forbidden" /> when the account may not change roles or the person is an Outside
        /// Collaborator, and <see cref="ErrorCodes.Unavailable" /> when the role cannot be changed.
        /// </returns>
        Task<ErrorOr<OrganizationMember>> ChangeRoleAsync(Guid organizationId, Guid memberId, OrganizationMembershipRole role, CancellationToken cancellationToken);

        /// <summary>
        /// Takes the access of a member away without removing them, so that they can be reactivated (SSS-OA-USR-N35).
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The deactivated member, or an error: <see cref="ErrorCodes.Conflict" /> when the organization would be left without an
        /// Organization Administrator, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<User>> DeactivateMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken);

        /// <summary>
        /// Gives a deactivated member their access back with their previous role.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The reactivated member, or an error: <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and <see cref="ErrorCodes.Unavailable" />.</returns>
        Task<ErrorOr<User>> ReactivateMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken);

        /// <summary>
        /// Removes a member from an organization; their account keeps existing.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The identifier of the removed member, or an error: <see cref="ErrorCodes.Conflict" /> when the organization would be
        /// left without an Organization Administrator, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<Guid>> RemoveMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken);

        /// <summary>
        /// Creates a user account in an organization, as an Organization Member (SSS-OA-USR-N35).
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The trimmed name and email address of the account.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The created member, or an error: <see cref="ErrorCodes.Conflict" /> with <see cref="ErrorFields.Email" /> in its
        /// metadata when another account uses the address, <see cref="ErrorCodes.Validation" /> with the refused field in its
        /// metadata, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" />
        /// and <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<User>> CreateAccountAsync(Guid organizationId, CreateAccountRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Gives an account another display name. The email address identifies the account and does not change.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account.</param>
        /// <param name="name">The trimmed new display name.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The member with the new name, or an error: <see cref="ErrorCodes.Validation" /> with <see cref="ErrorFields.Name" /> in
        /// its metadata, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<User>> UpdateAccountAsync(Guid organizationId, Guid memberId, string name, CancellationToken cancellationToken);

        /// <summary>
        /// Deletes a user account for good (SSS-OA-USR-N35).
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The identifier of the deleted account, or an error: <see cref="ErrorCodes.Conflict" /> when the organization would be
        /// left without an Organization Administrator, <see cref="ErrorCodes.NotFound" />, <see cref="ErrorCodes.Forbidden" /> and
        /// <see cref="ErrorCodes.Unavailable" />.
        /// </returns>
        Task<ErrorOr<Guid>> DeleteAccountAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken);
    }
}
