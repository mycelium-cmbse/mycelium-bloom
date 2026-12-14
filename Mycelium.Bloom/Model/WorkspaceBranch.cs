// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceBranch.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>Identifies the project and branch opened together in a workspace.</summary>
    /// <param name="ProjectId">The server project identity.</param>
    /// <param name="BranchId">The branch identity within that project.</param>
    public sealed record WorkspaceBranch(Guid ProjectId, Guid BranchId);
}
