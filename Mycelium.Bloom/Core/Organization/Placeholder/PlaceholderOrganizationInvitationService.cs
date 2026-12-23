// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationInvitationService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization.Placeholder
{
    using System.Security.Cryptography;
    using System.Text;

    using ErrorOr;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Answers with sample invitations sent by the administrators of a mocked organization until the Fabric client provides
    /// the real ones. It drops the expired ones and puts the most recently sent first; an invitation sent, sent again or
    /// cancelled is only echoed, never stored.
    /// </summary>
    /// <remarks>
    /// Placeholder of the invitations block, to be replaced by the Fabric client when it is bound; only the service
    /// registration changes then. The SDK has no invitation type, so the invitations are built here and not by the mocked
    /// data service.
    /// </remarks>
    public sealed class PlaceholderOrganizationInvitationService : IOrganizationInvitationService
    {
        /// <summary>
        /// The error returned for an identifier that no mocked organization has.
        /// </summary>
        private static readonly Error OrganizationNotFound = Error.NotFound(ErrorCodes.NotFound, "The organization does not exist.");

        /// <summary>
        /// The error returned for an invitation that is unknown or no longer pending.
        /// </summary>
        private static readonly Error InvitationNotFound = Error.NotFound(ErrorCodes.NotFound, "The invitation does not exist or no longer waits for an answer.");

        /// <summary>
        /// Provides the mocked organizations, their administrators and the current account.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Provides the current time, from which the age of each sample invitation gives its dates.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// The time during which an invitation can be accepted.
        /// </summary>
        private readonly TimeSpan lifetime;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderOrganizationInvitationService" /> class.
        /// </summary>
        /// <param name="mockedDataService">The provider of the mocked organizations.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="options">The organization options, which give the lifetime of an invitation.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public PlaceholderOrganizationInvitationService(IMockedDataService mockedDataService, TimeProvider timeProvider, IOptions<OrganizationOptions> options)
        {
            ArgumentNullException.ThrowIfNull(mockedDataService);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(options);

            this.mockedDataService = mockedDataService;
            this.timeProvider = timeProvider;
            this.lifetime = options.Value.InvitationLifetime;
        }

        /// <summary>
        /// Gets the sample invitations of an organization that have not expired.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The pending invitations, or a not found error when no mocked organization has this identifier.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<IReadOnlyList<InvitationSummary>>> GetPendingInvitationsAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindOrganization(organizationId) is not { } organization)
            {
                return OrganizationNotFound;
            }

            IReadOnlyList<InvitationSummary> pending = [.. this.CreatePending(organization).OrderByDescending(invitation => invitation.SentOn)];

            return await ErrorOrFactory.FromAsync(pending);
        }

        /// <summary>
        /// Echoes a new invitation as the current account would have sent it. The rules that refuse a member or a person already
        /// invited belong to the real service.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The trimmed identity and message.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The invitation, or the error of an unknown organization.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<InvitationSummary>> InviteMemberAsync(Guid organizationId, InviteMemberRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindOrganization(organizationId) is not { } organization)
            {
                return OrganizationNotFound;
            }

            var now = this.timeProvider.GetUtcNow().UtcDateTime;

            return await ErrorOrFactory.FromAsync(new InvitationSummary(Guid.NewGuid(), request.Identity, OrganizationMembershipRole.Member, this.mockedDataService.CurrentUser, now, now + this.lifetime));
        }

        /// <summary>
        /// Echoes a pending invitation as sent again now, with a new expiry.
        /// </summary>
        /// <param name="invitationId">The identifier of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The invitation as sent again, or a not found error when it is not pending.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<InvitationSummary>> ResendInvitationAsync(Guid invitationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindPending(invitationId) is not { } invitation)
            {
                return InvitationNotFound;
            }

            var now = this.timeProvider.GetUtcNow().UtcDateTime;

            return await ErrorOrFactory.FromAsync(invitation with { SentOn = now, ExpiresOn = now + this.lifetime });
        }

        /// <summary>
        /// Echoes the identifier of a pending invitation as cancelled.
        /// </summary>
        /// <param name="invitationId">The identifier of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the cancelled invitation, or a not found error when it is not pending.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<Guid>> CancelInvitationAsync(Guid invitationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (this.FindPending(invitationId) is null)
            {
                return InvitationNotFound;
            }

            return await ErrorOrFactory.FromAsync(invitationId);
        }

        /// <summary>
        /// Creates the stable identifier of an invitation from its organization and the invited identity.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="identity">The email address or the username of the invited person.</param>
        /// <returns>The identifier, the same at every call.</returns>
        private static Guid CreateId(Guid organizationId, string identity)
        {
            return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"invitation:{organizationId}:{identity.ToUpperInvariant()}")).AsSpan(0, 16));
        }

        /// <summary>
        /// Finds a mocked organization by its identifier.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <returns>The organization, or <see langword="null" /> when none has this identifier.</returns>
        private Organization FindOrganization(Guid organizationId)
        {
            return this.mockedDataService.Organizations.Values.FirstOrDefault(candidate => candidate.Id == organizationId);
        }

        /// <summary>
        /// Finds a sample invitation of any mocked organization that has not expired.
        /// </summary>
        /// <param name="invitationId">The identifier of the invitation.</param>
        /// <returns>The invitation, or <see langword="null" /> when none is pending with this identifier.</returns>
        private InvitationSummary FindPending(Guid invitationId)
        {
            return this.mockedDataService.Organizations.Values.SelectMany(this.CreatePending).FirstOrDefault(invitation => invitation.Id == invitationId);
        }

        /// <summary>
        /// Creates the sample invitations of an organization that have not expired, always as Organization Member and sent by
        /// its administrators. An expired one is created and dropped so that the service proves that it drops the invitations
        /// that no longer wait for an answer.
        /// </summary>
        /// <param name="organization">The organization.</param>
        /// <returns>The pending invitations, or none for an organization without administrator.</returns>
        private IEnumerable<InvitationSummary> CreatePending(Organization organization)
        {
            var senders = organization.InvolvedUser.Where(member => member.Role == OrganizationMembershipRole.Administrator).Select(member => member.User).OfType<User>().ToList();

            if (senders.Count == 0)
            {
                return [];
            }

            var now = this.timeProvider.GetUtcNow().UtcDateTime;
            InvitationSummary[] invitations =
            [
                new(CreateId(organization.Id, "a.nowak@example.org"), "a.nowak@example.org", OrganizationMembershipRole.Member, senders[0], now - TimeSpan.FromDays(2), now + TimeSpan.FromDays(5)),
                new(CreateId(organization.Id, "l.moreau"), "l.moreau", OrganizationMembershipRole.Member, senders[^1], now - TimeSpan.FromHours(5), now + TimeSpan.FromDays(7)),
                new(CreateId(organization.Id, "p.gomez@example.org"), "p.gomez@example.org", OrganizationMembershipRole.Member, senders[0], now - TimeSpan.FromDays(9), now - TimeSpan.FromDays(2))
            ];

            return invitations.Where(invitation => invitation.ExpiresOn > now);
        }
    }
}
