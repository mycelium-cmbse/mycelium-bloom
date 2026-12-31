// ------------------------------------------------------------------------------------------------
// <copyright file="UpdateOrganizationSettingsRequest.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Holds the organization settings to change. A value left <see langword="null" /> is not changed, so that a section of the
    /// page never overwrites what another section saved.
    /// </summary>
    /// <remarks>This placeholder transfer object will be replaced by the Fabric organization settings.</remarks>
    public sealed record UpdateOrganizationSettingsRequest
    {
        /// <summary>
        /// Gets a value indicating whether an organization member may create projects, or <see langword="null" /> to keep it.
        /// </summary>
        public bool? MembersCanCreateProjects { get; init; }

        /// <summary>
        /// Gets the project deletion policy, or <see langword="null" /> to keep it.
        /// </summary>
        public ProjectDeletionPolicy? DeletionPolicy { get; init; }

        /// <summary>
        /// Gets a value indicating whether branching is on by default for a new project, or <see langword="null" /> to keep it.
        /// </summary>
        public bool? BranchingEnabled { get; init; }
    }
}
