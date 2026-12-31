// ------------------------------------------------------------------------------------------------
// <copyright file="CreateAccountRequest.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>
    /// Describes a user account that an Organization Administrator creates in an organization (SSS-OA-USR-N35). The
    /// account joins as an Organization Member: the role is never chosen at creation (SSS-FB-AUTH-L0Z).
    /// </summary>
    /// <remarks>
    /// Placeholder transfer object, to be replaced by the request of the Fabric API when the Fabric client is bound.
    /// </remarks>
    /// <param name="Name">The trimmed display name of the person.</param>
    /// <param name="Email">The trimmed email address, which identifies the account.</param>
    public sealed record CreateAccountRequest(string Name, string Email);
}
