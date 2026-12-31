// ------------------------------------------------------------------------------------------------
// <copyright file="CreateOrganizationRequest.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>
    /// Describes an organization to create.
    /// </summary>
    /// <remarks>This placeholder transfer object will be replaced by the request of the Fabric API.</remarks>
    /// <param name="Name">The name of the organization.</param>
    /// <param name="Slug">The slug that designates the organization in an address.</param>
    /// <param name="Description">The description of the organization, possibly empty.</param>
    public sealed record CreateOrganizationRequest(string Name, string Slug, string Description);
}
