// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Transactions
{
    using ErrorOr;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.SDK.REST;

    using ReactiveUI;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    /// <summary>Adds the active workspace target to SDK submissions without owning pending edits or model publication.</summary>
    public sealed class TransactionService : ReactiveObject, ITransactionService, IDisposable
    {
        /// <summary>The authority for the active workspace target.</summary>
        private readonly IWorkspaceContextService workspace;

        /// <summary>The SDK owner of commit construction and submission.</summary>
        private readonly ICommitService commits;

        /// <summary>Serializes in-flight count changes and their reactive publication.</summary>
        private readonly object gate = new();

        /// <summary>Allows only one SDK submission at a time for this circuit.</summary>
        private readonly SemaphoreSlim submissionGate = new(1, 1);

        /// <summary>Completes once shutdown has been requested and all accepted calls have left.</summary>
        private readonly TaskCompletionSource stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The number of accepted calls, including those waiting to submit.</summary>
        private int submissions;

        /// <summary>Prevents new submissions and publication after the circuit scope ends.</summary>
        private bool isDisposed;

        /// <summary>Gets whether at least one submission is still in progress.</summary>
        public bool IsCommitting
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Creates a circuit-scoped submission boundary using existing context and SDK services.</summary>
        /// <param name="workspace">The active workspace context.</param>
        /// <param name="commits">The SDK commit service.</param>
        /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
        public TransactionService(IWorkspaceContextService workspace, ICommitService commits)
        {
            this.workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
            this.commits = commits ?? throw new ArgumentNullException(nameof(commits));
        }

        /// <summary>Forwards one submission and returns its result without clearing changes or publishing model notifications.</summary>
        /// <param name="changes">The caller-owned SDK change set.</param>
        /// <param name="description">The commit description.</param>
        /// <returns>The SDK result, or an error when the workspace is missing or changes before submission.</returns>
        /// <exception cref="ObjectDisposedException">The circuit scope ended before submission began.</exception>
        public async Task<ErrorOr<Commit>> SubmitAsync(ChangeSet changes, string description)
        {
            var target = this.workspace.ActiveBranch;

            if (target is null)
            {
                return Error.Validation(ErrorCodes.Validation, "Open a project and branch before submitting model edits.");
            }

            this.BeginSubmission();
            var entered = false;

            try
            {
                await this.submissionGate.WaitAsync().ConfigureAwait(false);
                entered = true;
                Task<ErrorOr<Commit>> submission;

                lock (this.gate)
                {
                    ObjectDisposedException.ThrowIf(this.isDisposed, this);
                    this.IsCommitting = true;
                    ObjectDisposedException.ThrowIf(this.isDisposed, this);

                    if (!ReferenceEquals(target, this.workspace.ActiveBranch))
                    {
                        return Error.Conflict(ErrorCodes.Conflict, "The workspace changed before the model edits could be submitted.");
                    }

                    submission = this.commits.CommitAsync(target.ProjectId, target.BranchId, changes, description);
                }

                return await submission.ConfigureAwait(false);
            }
            finally
            {
                if (entered)
                {
                    this.submissionGate.Release();
                }

                this.EndSubmission();
            }
        }

        /// <summary>Stops accepting work and releases synchronization after all accepted calls leave.</summary>
        public void Dispose()
        {
            lock (this.gate)
            {
                if (this.isDisposed)
                {
                    return;
                }

                this.isDisposed = true;
                this.IsCommitting = false;

                if (this.submissions == 0)
                {
                    this.submissionGate.Dispose();
                    this.stopped.TrySetResult();
                }
            }
        }

        /// <summary>Stops admission and asynchronously waits for accepted submissions to finish cleanup.</summary>
        /// <returns>The completion of transaction cleanup without closing the shared SDK session.</returns>
        public Task StopAsync()
        {
            this.Dispose();
            return this.stopped.Task;
        }

        /// <summary>Reserves the submission lifetime before notifying observers or awaiting the SDK.</summary>
        /// <exception cref="ObjectDisposedException">The circuit scope has ended.</exception>
        private void BeginSubmission()
        {
            lock (this.gate)
            {
                ObjectDisposedException.ThrowIf(this.isDisposed, this);
                this.submissions++;
            }
        }

        /// <summary>Completes one accepted call without publishing after circuit disposal.</summary>
        private void EndSubmission()
        {
            lock (this.gate)
            {
                this.submissions--;

                if (!this.isDisposed)
                {
                    this.IsCommitting = this.submissions > 0;
                }
                else if (this.submissions == 0)
                {
                    this.submissionGate.Dispose();
                    this.stopped.TrySetResult();
                }
            }
        }
    }
}
