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

    using Mycelium.SDK.POCO;

    /// <summary>
    /// Provides the people of an organization as the users of the SDK, linked to the organization and to its projects by the
    /// relationships of the SDK (an <c>OrganizationMember</c> for a member, a <c>ProjectMember</c> for an Outside Collaborator). Every answer is an <see cref="ErrorOr{TValue}" />: an
    /// unknown organization or an account that may not see its people is a typed error, never an exception. It brings the
    /// people only: counting and narrowing them is done by whoever shows them.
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
    }
}
