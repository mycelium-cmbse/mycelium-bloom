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
    /// <summary>
    /// Holds the organization defaults that the screens read.
    /// </summary>
    /// <remarks>This placeholder transfer object will be replaced by the Fabric organization settings.</remarks>
    /// <param name="BranchingEnabled">A value indicating whether branching is on by default for a new project.</param>
    /// <param name="InvitationLifetime">The time during which an invitation can be accepted, set by the server.</param>
    public sealed record OrganizationSettings(bool BranchingEnabled, TimeSpan InvitationLifetime);
}
