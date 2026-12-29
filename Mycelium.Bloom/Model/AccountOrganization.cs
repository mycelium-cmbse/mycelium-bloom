// ------------------------------------------------------------------------------------------------
// <copyright file="AccountOrganization.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    using Mycelium.SDK.POCO;

    /// <summary>
    /// Describes an organization that the current account belongs to, with the role of the account in it.
    /// </summary>
    /// <remarks>
    /// Provisional front-end model: the SDK organization has no slug yet, and the role comes from the membership of the account.
    /// The transfer object of the Fabric API replaces this record when the Fabric client is bound.
    /// </remarks>
    /// <param name="Organization">The organization, with its projects and members.</param>
    /// <param name="Slug">The slug that designates the organization in an address.</param>
    /// <param name="Role">The role of the account in the organization.</param>
    public sealed record AccountOrganization(Organization Organization, string Slug, OrganizationMembershipRole Role);
}
