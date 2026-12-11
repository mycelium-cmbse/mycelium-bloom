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
    using System.Threading.Channels;

    using ErrorOr;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.REST;

    using ReactiveUI;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    /// <summary>Adds the active workspace target to SDK submissions without owning pending edits or model publication.</summary>
    public sealed class TransactionService : ReactiveObject, ITransactionService, IDisposable, IAsyncDisposable
    {
        /// <summary>The authority for the active workspace target.</summary>
        private readonly IWorkspaceContextService workspace;

        /// <summary>The SDK owner of commit construction and submission.</summary>
        private readonly ICommitService commits;

        /// <summary>The native counted queue consumed exclusively by the processing loop.</summary>
        private readonly Channel<Submission> queue = Channel.CreateUnbounded<Submission>(new UnboundedChannelOptions { AllowSynchronousContinuations = true });

        /// <summary>The lifetime of the single sequential processing loop.</summary>
        private readonly Task processing;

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
            this.processing = this.ProcessQueueAsync();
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

            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            ObjectDisposedException.ThrowIf(!this.queue.Writer.TryWrite(new Submission(target, changes, description, completion)), this);
            return await completion.Task.ConfigureAwait(false);
        }

        /// <summary>Closes admission without blocking an in-flight SDK call.</summary>
        public void Dispose()
        {
            this.queue.Writer.TryComplete();
            this.IsCommitting = false;
        }

        /// <summary>Closes admission and asynchronously waits for the processing loop to leave the SDK boundary.</summary>
        /// <returns>The completion of the sequential processing loop.</returns>
        public ValueTask DisposeAsync()
        {
            return new ValueTask(this.StopAsync());
        }

        /// <summary>Stops admission and asynchronously waits for accepted submissions to finish cleanup.</summary>
        /// <returns>The completion of transaction cleanup without closing the shared SDK session.</returns>
        public Task StopAsync()
        {
            this.Dispose();
            return this.processing;
        }

        /// <summary>Processes queued actions in order without holding synchronization across SDK calls or notifications.</summary>
        /// <returns>The completion of all accepted result deliveries after the queue closes.</returns>
        private async Task ProcessQueueAsync()
        {
            await foreach (var submission in this.queue.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                try
                {
                    submission.Completion.TrySetResult(await this.ProcessSubmissionAsync(submission).ConfigureAwait(false));
                }
                catch (Exception exception)
                {
                    submission.Completion.TrySetException(exception);
                }
            }
        }

        /// <summary>Submits one captured action and projects the remaining work before delivering its result.</summary>
        /// <param name="submission">The queued action whose target must still be current.</param>
        /// <returns>The SDK result or a conflict when the workspace changed.</returns>
        /// <exception cref="ObjectDisposedException">Admission closed before the SDK call began.</exception>
        private async Task<ErrorOr<Commit>> ProcessSubmissionAsync(Submission submission)
        {
            try
            {
                ObjectDisposedException.ThrowIf(!await this.queue.Writer.WaitToWriteAsync().ConfigureAwait(false), this);
                this.IsCommitting = true;
                ObjectDisposedException.ThrowIf(!await this.queue.Writer.WaitToWriteAsync().ConfigureAwait(false), this);

                return ReferenceEquals(submission.Target, this.workspace.ActiveBranch)
                    ? await this.commits.CommitAsync(submission.Target.ProjectId, submission.Target.BranchId, submission.Changes, submission.Description).ConfigureAwait(false)
                    : Error.Conflict(ErrorCodes.Conflict, "The workspace changed before the model edits could be submitted.");
            }
            finally
            {
                if (await this.queue.Writer.WaitToWriteAsync().ConfigureAwait(false))
                {
                    this.IsCommitting = this.queue.Reader.Count > 0;
                }
            }
        }

        /// <summary>Captures one caller-owned action and the result awaited by its caller.</summary>
        /// <param name="Target">The immutable workspace opening captured at admission.</param>
        /// <param name="Changes">The caller-owned SDK change set.</param>
        /// <param name="Description">The commit description.</param>
        /// <param name="Completion">The result delivery for this action only.</param>
        private sealed record Submission(WorkspaceBranch Target, ChangeSet Changes, string Description, TaskCompletionSource<ErrorOr<Commit>> Completion);
    }
}
