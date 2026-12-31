// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationMemberService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization.Placeholder
{
    using ErrorOr;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Answers with the mocked people until the Fabric client provides the real ones: the members of the organization and the
    /// Outside Collaborators of its projects. It applies two rules: an Outside Collaborator is listed to an Organization
    /// Administrator only, and a deleted account is never listed, since it no longer exists (SSS-OA-USR-N35).
    /// </summary>
    /// <remarks>
    /// Placeholder of the members page, to be replaced by the Fabric client when it is bound; only the service
    /// registration changes then. It echoes every change: who may change a member (<see cref="ErrorCodes.Forbidden" />)
    /// and the rule that keeps an Organization Administrator (<see cref="ErrorCodes.Conflict" />) are later logic issues.
    /// </remarks>
    public sealed class PlaceholderOrganizationMemberService : IOrganizationMemberService
    {
        /// <summary>
        /// The error returned for an identifier that no sample person of the organization has.
        /// </summary>
        private static readonly Error MemberNotFound = Error.NotFound(ErrorCodes.NotFound, "The member does not exist.");

        /// <summary>
        /// The error returned for an email address that another mocked account uses.
        /// </summary>
        private static readonly Error EmailTaken = Error.Conflict(ErrorCodes.Conflict, "An account already uses this email address.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Email });

        /// <summary>
        /// Provides the role that the placeholder gives to the current account.
        /// </summary>
        private readonly IOptions<OrganizationOptions> options;

        /// <summary>
        /// Provides the mocked organizations, their members and their projects.
        /// </summary>
        private readonly IMockedDataService mockedDataService;

        /// <summary>
        /// Provides the time at which a created account joins the organization.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlaceholderOrganizationMemberService" /> class.
        /// </summary>
        /// <param name="options">The organization options, which hold the role of the current account.</param>
        /// <param name="mockedDataService">The provider of the mocked organizations.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public PlaceholderOrganizationMemberService(IOptions<OrganizationOptions> options, IMockedDataService mockedDataService, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(mockedDataService);
            ArgumentNullException.ThrowIfNull(timeProvider);

            this.options = options;
            this.mockedDataService = mockedDataService;
            this.timeProvider = timeProvider;
        }

        /// <summary>
        /// Gets the mocked people of an organization.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The people, or a not found error when no mocked organization has this identifier.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<IReadOnlyList<User>>> GetMembersAsync(Guid organizationId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var found = this.mockedDataService.FindOrganization(organizationId);

            if (found.IsError)
            {
                return found.Errors;
            }

            var organization = found.Value;

            var members = organization.InvolvedUser.Select(membership => membership.User).OfType<User>();
            var canSeeCollaborators = this.options.Value.PlaceholderRole == OrganizationMembershipRole.Administrator;
            var collaborators = canSeeCollaborators ? organization.Projects.SelectMany(project => project.Involves).Where(member => member.IsOutsideCollaborator).Select(member => member.User).OfType<User>() : [];
            IReadOnlyList<User> people = [.. members.Concat(collaborators).Distinct().Where(user => user.Status != ActivationStatus.Deleted)];

            return await ErrorOrFactory.FromAsync(people);
        }

        /// <summary>
        /// Echoes the membership of a mocked member with a new role. The mocked membership itself is not changed, and the rule
        /// that keeps an Organization Administrator belongs to the real service.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="role">The new role.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The membership with the new role, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<OrganizationMember>> ChangeRoleAsync(Guid organizationId, Guid memberId, OrganizationMembershipRole role, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;

            return this.FindMembership(organizationId, memberId, cancellationToken).Then(membership => new OrganizationMember { Id = membership.Id, User = membership.User, OwningOrganization = membership.OwningOrganization, Role = role, CreatedOn = membership.CreatedOn, CreatedBy = membership.CreatedBy, UpdatedOn = membership.UpdatedOn, UpdatedBy = membership.UpdatedBy });
        }

        /// <summary>
        /// Echoes the account of a mocked member as deactivated, without changing the mocked account.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The deactivated account, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<User>> DeactivateMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;

            return this.FindMembership(organizationId, memberId, cancellationToken).Then(membership => Copy(membership.User, membership.User.UserName, ActivationStatus.Suspended));
        }

        /// <summary>
        /// Echoes the account of a mocked member as active again, without changing the mocked account.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The reactivated account, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<User>> ReactivateMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;

            return this.FindMembership(organizationId, memberId, cancellationToken).Then(membership => Copy(membership.User, membership.User.UserName, ActivationStatus.Active));
        }

        /// <summary>
        /// Echoes the removal of a mocked member, without changing the mocked organization.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the removed member, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<Guid>> RemoveMemberAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;

            return this.FindMembership(organizationId, memberId, cancellationToken).Then(membership => membership.User.Id);
        }

        /// <summary>
        /// Echoes a new account of a mocked organization as a member who has not signed in yet, without adding it to the mocked
        /// data. An address that a mocked account already uses is refused.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The trimmed name and email address of the account.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The created account with its membership, or the error that tells why it cannot be created.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<User>> CreateAccountAsync(Guid organizationId, CreateAccountRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            var found = this.mockedDataService.FindOrganization(organizationId);

            if (found.IsError)
            {
                return found.Errors;
            }

            if (this.mockedDataService.Users.Any(user => string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase)))
            {
                return EmailTaken;
            }

            var now = this.timeProvider.GetUtcNow().UtcDateTime;
            var created = new User { Id = Guid.NewGuid(), UserName = request.Name, Email = request.Email, Status = ActivationStatus.Pending, CreatedOn = now, UpdatedOn = now };
            created.IsPartOfOrganizations = [new OrganizationMember { Id = Guid.NewGuid(), User = created, OwningOrganization = found.Value, Role = OrganizationMembershipRole.Member, CreatedOn = now, UpdatedOn = now }];

            return await ErrorOrFactory.FromAsync(created);
        }

        /// <summary>
        /// Echoes the account of a mocked member with a new name, without changing the mocked account.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="name">The trimmed new name.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The renamed account, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public async Task<ErrorOr<User>> UpdateAccountAsync(Guid organizationId, Guid memberId, string name, CancellationToken cancellationToken)
        {
            await Task.CompletedTask;

            return this.FindMembership(organizationId, memberId, cancellationToken).Then(membership => Copy(membership.User, name, membership.User.Status));
        }

        /// <summary>
        /// Echoes the deletion of the account of a mocked member, without changing the mocked data.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the deleted account, or not found when the account holds no membership of the organization.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        public Task<ErrorOr<Guid>> DeleteAccountAsync(Guid organizationId, Guid memberId, CancellationToken cancellationToken)
        {
            return this.RemoveMemberAsync(organizationId, memberId, cancellationToken);
        }

        /// <summary>
        /// Copies an account with another name or activation status, so that the mocked account keeps its own.
        /// </summary>
        /// <param name="user">The account.</param>
        /// <param name="userName">The name of the copy.</param>
        /// <param name="status">The status of the copy.</param>
        /// <returns>The copy.</returns>
        private static User Copy(IUser user, string userName, ActivationStatus status)
        {
            return new User { Id = user.Id, UserName = userName, Email = user.Email, Status = status, ExternalIdentifier = user.ExternalIdentifier, CreatedOn = user.CreatedOn, CreatedBy = user.CreatedBy, UpdatedOn = user.UpdatedOn, UpdatedBy = user.UpdatedBy, IsPartOfOrganizations = user.IsPartOfOrganizations, IsPartOfProjects = user.IsPartOfProjects };
        }

        /// <summary>
        /// Finds the membership of a mocked member. An Outside Collaborator holds none, so nothing can change for them here.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="memberId">The identifier of the account of the member.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The membership, or a not found error.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the request is cancelled.</exception>
        private ErrorOr<IOrganizationMember> FindMembership(Guid organizationId, Guid memberId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var found = this.mockedDataService.FindOrganization(organizationId);

            if (found.IsError)
            {
                return found.Errors;
            }

            return found.Value.InvolvedUser.FirstOrDefault(membership => membership.User?.Id == memberId) is { } membership ? ErrorOrFactory.From(membership) : MemberNotFound;
        }
    }
}
