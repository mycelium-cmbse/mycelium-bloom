// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionImpact.cs" company="Starion Group S.A.">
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
    /// Describes what the deletion of a project would remove, which projects use it, the deletion policy of its organization,
    /// and whether the server refuses the deletion under that policy.
    /// </summary>
    /// <remarks>
    /// Placeholder transfer object, to be replaced by the response of the Fabric API when the Fabric client is bound. The
    /// verdict comes from the server, because the Systems Modeling API leaves the detection of a blocking use to the service
    /// provider (clause 7.2.1, deleteProject) and a list of project names cannot tell which commits are used.
    /// </remarks>
    /// <param name="BranchCount">The number of branches of the project.</param>
    /// <param name="TagCount">The number of tags of the project.</param>
    /// <param name="MemberCount">The number of members who would lose access.</param>
    /// <param name="UsingProjects">The names of the other projects that use the project.</param>
    /// <param name="Policy">The deletion policy of the organization.</param>
    /// <param name="IsBlocked">A value indicating whether the deletion policy refuses the deletion.</param>
    public sealed record ProjectDeletionImpact(int BranchCount, int TagCount, int MemberCount, IReadOnlyList<string> UsingProjects, ProjectDeletionPolicy Policy, bool IsBlocked)
    {
        /// <summary>
        /// Gets a value indicating whether other projects use the project.
        /// </summary>
        public bool IsUsed => this.UsingProjects.Count > 0;
    }
}
