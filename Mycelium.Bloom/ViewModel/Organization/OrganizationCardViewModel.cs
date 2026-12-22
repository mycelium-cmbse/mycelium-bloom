// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationCardViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Globalization;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Presents an organization of the current account as a card: its name, the role of the account worded as an organization
    /// role, its project and member counts read from its lists, and the address of its overview.
    /// </summary>
    public sealed class OrganizationCardViewModel
    {
        /// <summary>
        /// The number of collaborator colours that a tile takes its colour from, as the avatars of the members.
        /// </summary>
        private const int TileColorCount = 12;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrganizationCardViewModel" /> class.
        /// </summary>
        /// <param name="organization">The organization of the account.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="organization" /> is <see langword="null" />.</exception>
        public OrganizationCardViewModel(AccountOrganization organization)
        {
            ArgumentNullException.ThrowIfNull(organization);

            this.Name = organization.Organization.Name ?? string.Empty;
            this.IsAdministrator = organization.Role != OrganizationMembershipRole.Member;
            this.RoleLabel = this.IsAdministrator ? "Organization Administrator" : "Organization Member";
            this.ProjectsText = "project".ToQuantity(organization.Organization.Projects.Count);
            this.MembersText = "member".ToQuantity(organization.Organization.InvolvedUser.Count(member => member.User.Status != ActivationStatus.Deleted));
            this.Href = OrganizationRoutes.GetOrganizationPath(organization.Slug, OrganizationSection.Overview);
            this.Initial = this.Name.Length == 0 ? string.Empty : char.ToUpperInvariant(this.Name[0]).ToString();
            var tileColor = (int)(this.Name.Aggregate(0u, (sum, letter) => unchecked(sum + letter)) % TileColorCount) + 1;
            this.TileStyle = string.Create(CultureInfo.InvariantCulture, $"background: var(--collaborator-c{tileColor:D2})");
        }

        /// <summary>
        /// Gets the first letter of the name in upper case, shown on the tile.
        /// </summary>
        public string Initial { get; }

        /// <summary>
        /// Gets the style that colours the tile with one of the collaborator colours, as the avatars of the members. The colour
        /// comes from the name, so that an organization keeps the same colour on every load.
        /// </summary>
        public string TileStyle { get; }

        /// <summary>
        /// Gets the name of the organization.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets a value indicating whether the account administers the organization; an owner administers it.
        /// </summary>
        public bool IsAdministrator { get; }

        /// <summary>
        /// Gets the role of the account, worded as an organization role.
        /// </summary>
        public string RoleLabel { get; }

        /// <summary>
        /// Gets the number of projects of the organization, in words.
        /// </summary>
        public string ProjectsText { get; }

        /// <summary>
        /// Gets the number of members of the organization, in words; a deleted account is not counted, as on the members page (SSS-OA-USR-N35).
        /// </summary>
        public string MembersText { get; }

        /// <summary>
        /// Gets the address of the overview of the organization.
        /// </summary>
        public string Href { get; }
    }
}
