// ------------------------------------------------------------------------------------------------
// <copyright file="MemberRowViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Globalization;

    using Mycelium.SDK.POCO;

    /// <summary>
    /// Holds one row of the members list: the user as the SDK describes them, their role in the organization read from their
    /// membership, when they joined and were last active in words, whether the current account may change their role, and the
    /// entries of the menu of the row. The avatar of the user is the view's.
    /// </summary>
    public sealed class MemberRowViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MemberRowViewModel" /> class from the relationships of the user.
        /// </summary>
        /// <param name="user">The person to show, with their relationships.</param>
        /// <param name="organizationId">The identifier of the organization whose people are listed.</param>
        /// <param name="now">The current time, from which the last activity is told.</param>
        /// <param name="canChangeRoles">Whether the current account may change the roles of the members.</param>
        /// <param name="buildActions">Builds the entries of the menu of the row from the row, or <see langword="null" /> for no menu entry.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="user" /> is <see langword="null" />.</exception>
        public MemberRowViewModel(User user, Guid organizationId, DateTimeOffset now, bool canChangeRoles = false, Func<MemberRowViewModel, IReadOnlyList<RowAction<MemberRowViewModel>>> buildActions = null)
            : this(user, user?.IsPartOfOrganizations.FirstOrDefault(member => member.OwningOrganization.Id == organizationId), now, canChangeRoles, buildActions)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="MemberRowViewModel" /> class from a membership, such as the one a role
        /// change returns.
        /// </summary>
        /// <param name="user">The person to show, with their relationships.</param>
        /// <param name="membership">The membership of the person in the organization, or <see langword="null" /> for an Outside Collaborator.</param>
        /// <param name="now">The current time, from which the last activity is told.</param>
        /// <param name="canChangeRoles">Whether the current account may change the roles of the members.</param>
        /// <param name="buildActions">Builds the entries of the menu of the row from the row, or <see langword="null" /> for no menu entry.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="user" /> is <see langword="null" />.</exception>
        public MemberRowViewModel(User user, IOrganizationMember membership, DateTimeOffset now, bool canChangeRoles, Func<MemberRowViewModel, IReadOnlyList<RowAction<MemberRowViewModel>>> buildActions = null)
        {
            ArgumentNullException.ThrowIfNull(user);

            var joinedOn = membership?.CreatedOn ?? user.IsPartOfProjects.Select(member => member.CreatedOn).DefaultIfEmpty(user.CreatedOn).Min();

            this.User = user;
            this.Role = membership?.Role;
            this.CanChangeRole = canChangeRoles && this.Role is OrganizationMembershipRole.Administrator or OrganizationMembershipRole.Member;
            this.JoinedText = joinedOn.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            this.LastActiveText = user.UpdatedOn > user.CreatedOn
                ? new DateTimeOffset(DateTime.SpecifyKind(user.UpdatedOn, DateTimeKind.Utc)).Humanize(now, CultureInfo.InvariantCulture)
                : "Never";
            this.Actions = buildActions?.Invoke(this) ?? [];
        }

        /// <summary>
        /// Gets the user.
        /// </summary>
        public User User { get; }

        /// <summary>
        /// Gets the role of the user in the organization, or <see langword="null" /> for an Outside Collaborator, who has no
        /// membership in it.
        /// </summary>
        public OrganizationMembershipRole? Role { get; }

        /// <summary>
        /// Gets a value indicating whether the menu of the row offers Change role: the account may change roles and the person
        /// is an Organization Administrator or an Organization Member. The owner is not, because the dialog offers only those two
        /// roles and ownership moves only by a transfer; an Outside Collaborator holds no organization role.
        /// </summary>
        public bool CanChangeRole { get; }

        /// <summary>
        /// Gets the month and the year in which the user joined the organization or was given access to one of its projects.
        /// </summary>
        public string JoinedText { get; }

        /// <summary>
        /// Gets how long ago the user last contributed, in words, or "Never" for a user who did not contribute since their
        /// creation. A contribution is a change to the model, such as a commit, never a sign-in; the SDK has no such date yet,
        /// so the last update of the user stands for it until Fabric provides the last commit.
        /// </summary>
        public string LastActiveText { get; }

        /// <summary>
        /// Gets the entries of the menu of the row, only those the account may choose, built by the list that owns the commands.
        /// </summary>
        public IReadOnlyList<RowAction<MemberRowViewModel>> Actions { get; }
    }
}
