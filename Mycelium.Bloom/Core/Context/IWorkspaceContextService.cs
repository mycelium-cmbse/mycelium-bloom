// ------------------------------------------------------------------------------------------------
// <copyright file="IWorkspaceContextService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Context
{
    using Mycelium.Bloom.Model;

    /// <summary>Owns the active workspace branch independently of its presentation.</summary>
    public interface IWorkspaceContextService
    {
        /// <summary>Gets the active target, or null when no branch is open on the current connection.</summary>
        /// <remarks>The same immutable instance is retained until the workspace is reactivated or cleared.</remarks>
        WorkspaceBranch ActiveBranch { get; }

        /// <summary>Activates a project and branch on the current connection without loading or editing the model.</summary>
        /// <param name="projectId">The project selected by the workspace-opening workflow.</param>
        /// <param name="branchId">The branch selected within that project.</param>
        /// <exception cref="ArgumentException">An identity is empty.</exception>
        /// <exception cref="InvalidOperationException">No server connection is open.</exception>
        void ActivateBranch(Guid projectId, Guid branchId);

        /// <summary>Clears the active target when the workspace closes.</summary>
        void Clear();
    }
}
