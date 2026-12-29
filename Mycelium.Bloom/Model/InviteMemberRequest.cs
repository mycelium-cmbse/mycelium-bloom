// ------------------------------------------------------------------------------------------------
// <copyright file="InviteMemberRequest.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>
    /// Describes an invitation to join an organization as an Organization Member (SSS-FB-AUTH-L0Z): the role is never
    /// chosen at invitation.
    /// </summary>
    /// <remarks>
    /// Placeholder transfer object, to be replaced by the request of the Fabric API when the Fabric client is bound.
    /// </remarks>
    /// <param name="Identity">The trimmed email address or username of the invited person.</param>
    /// <param name="Message">The trimmed personal message, possibly empty.</param>
    public sealed record InviteMemberRequest(string Identity, string Message);
}
