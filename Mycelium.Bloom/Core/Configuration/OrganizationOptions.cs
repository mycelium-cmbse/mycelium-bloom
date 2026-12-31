// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationOptions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Configuration
{
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK;

    /// <summary>
    /// Provides strongly typed application configuration for the organization screens.
    /// </summary>
    public sealed class OrganizationOptions
    {
        /// <summary>
        /// The configuration section containing the organization settings.
        /// </summary>
        public const string SectionName = "Organization";

        /// <summary>
        /// Gets or sets the role that the placeholder service gives to the current account in every organization,
        /// so that every variant of every screen can be seen. The administrator by default; a local
        /// <c>appsettings.Development.json</c> can choose another role.
        /// </summary>
        public OrganizationMembershipRole PlaceholderRole { get; set; } = OrganizationMembershipRole.Administrator;

        /// <summary>
        /// Gets or sets a value indicating whether the placeholder service gives the Installation Administrator role to the
        /// current account, so that the installation administration and its absence can both be seen. Off by default; the
        /// development settings turn it on.
        /// </summary>
        public bool PlaceholderInstallationAdministrator { get; set; }

        /// <summary>
        /// Gets or sets the project deletion policy that the placeholder service gives to every organization, so that the
        /// delete project dialog can be seen under each policy. A local <c>appsettings.Development.json</c> can choose
        /// another policy.
        /// </summary>
        public ProjectDeletionPolicy PlaceholderDeletionPolicy { get; set; } = ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed;

        /// <summary>
        /// Gets or sets a value indicating whether the placeholder service gives the current account no organization, so that the
        /// first-run state of the account page can be seen. Off by default; a local <c>appsettings.Development.json</c> can turn
        /// it on.
        /// </summary>
        public bool PlaceholderFirstRun { get; set; }
    }
}
