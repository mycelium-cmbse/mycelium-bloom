// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationMembershipRoleExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    /// <summary>
    /// Gives the rights that an organization role grants, so that every screen classifies a role the same way.
    /// </summary>
    public static class OrganizationMembershipRoleExtensions
    {
        /// <summary>
        /// Defines the rights that an organization role grants.
        /// </summary>
        /// <param name="role">The role of a member of the organization.</param>
        extension(OrganizationMembershipRole role)
        {
            /// <summary>
            /// Gets a value indicating whether the role administers the organization: an Organization Administrator or the
            /// owner. Any other role, an unknown one included, does not.
            /// </summary>
            public bool IsAdministrator => role is OrganizationMembershipRole.Administrator or OrganizationMembershipRole.Owner;
        }
    }
}
