// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationSettings.cs" company="Starion Group S.A.">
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
    /// Holds the policies and the defaults of an organization.
    /// </summary>
    /// <remarks>This placeholder transfer object will be replaced by the Fabric organization settings.</remarks>
    /// <param name="MembersCanCreateProjects">A value indicating whether an organization member may create projects.</param>
    /// <param name="DeletionPolicy">What the use of a project by others does to its deletion.</param>
    /// <param name="BranchingEnabled">A value indicating whether branching is on by default for a new project.</param>
    /// <param name="InvitationLifetime">The time during which an invitation can be accepted, set by the server.</param>
    public sealed record OrganizationSettings(bool MembersCanCreateProjects, ProjectDeletionPolicy DeletionPolicy, bool BranchingEnabled, TimeSpan InvitationLifetime);
}
