// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceContextService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Context
{
    using Mycelium.Bloom.Model;

    using SySML2.NET.REST;

    /// <summary>Retains one workspace target bound to the native SDK connection that opened it.</summary>
    public sealed class WorkspaceContextService : IWorkspaceContextService
    {
        /// <summary>The borrowed read-only context of the shared SDK session.</summary>
        private readonly ISessionContext session;

        /// <summary>The atomically replaced target and its connection identity.</summary>
        private BranchBinding binding;

        /// <summary>Gets the active target only while its original connection remains open.</summary>
        public WorkspaceBranch ActiveBranch
        {
            get
            {
                var current = Volatile.Read(ref this.binding);
                return current is not null && ReferenceEquals(current.Client, this.session.Client) ? current.Branch : null;
            }
        }

        /// <summary>Creates a context without opening another session or owning its model.</summary>
        /// <param name="session">The read-only native context shared with the SDK session service.</param>
        /// <exception cref="ArgumentNullException">The session context is null.</exception>
        public WorkspaceContextService(ISessionContext session)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
        }

        /// <summary>Activates the supplied target on the current connection without issuing a request.</summary>
        /// <param name="projectId">The project selected by the workspace-opening workflow.</param>
        /// <param name="branchId">The branch selected within that project.</param>
        /// <exception cref="ArgumentException">An identity is empty.</exception>
        /// <exception cref="InvalidOperationException">No server connection is open.</exception>
        public void ActivateBranch(Guid projectId, Guid branchId)
        {
            if (projectId == Guid.Empty)
            {
                throw new ArgumentException("A project identity is required.", nameof(projectId));
            }

            if (branchId == Guid.Empty)
            {
                throw new ArgumentException("A branch identity is required.", nameof(branchId));
            }

            var client = this.session.Client ?? throw new InvalidOperationException("A server connection must be open before activating a branch.");
            Volatile.Write(ref this.binding, new BranchBinding(new WorkspaceBranch(projectId, branchId), client));
        }

        /// <summary>Clears the target without closing or disposing the borrowed session.</summary>
        public void Clear()
        {
            Volatile.Write(ref this.binding, null);
        }

        /// <summary>Pairs a workspace target with the connection that owns its identities.</summary>
        /// <param name="Branch">The atomic project and branch pair.</param>
        /// <param name="Client">The native connection identity, never used to send requests here.</param>
        private sealed record BranchBinding(WorkspaceBranch Branch, IPsmApiClient Client);
    }
}
