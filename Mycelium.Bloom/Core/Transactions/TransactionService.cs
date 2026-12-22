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

    using Mycelium.SDK.REST;

    using ReactiveUI;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    /// <summary>Adds the active workspace target to SDK submissions without owning pending edits or model publication.</summary>
    public sealed class TransactionService : ReactiveObject, ITransactionService, IDisposable, IAsyncDisposable
    {
        /// <summary>The circuit session that owns the connection and loaded branch.</summary>
        private readonly ISessionService session;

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
        /// <param name="session">The same SDK session used for branch loading and commit submission.</param>
        /// <param name="commits">The SDK commit service.</param>
        /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
        public TransactionService(ISessionService session, ICommitService commits)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.commits = commits ?? throw new ArgumentNullException(nameof(commits));
            this.processing = this.ProcessQueueAsync();
        }

        /// <summary>Forwards one submission and returns its result without clearing changes or publishing model notifications.</summary>
        /// <remarks>
        /// The queue rechecks the captured client and logical branch, not the branch navigation history.
        /// SDK admission ends retirement cancellation so an accepted write can return its original response or diagnostics without a retry.
        /// </remarks>
        /// <param name="changes">The caller-owned SDK change set.</param>
        /// <param name="description">The commit description.</param>
        /// <returns>The SDK result, or an error when the workspace is missing or changes before submission.</returns>
        /// <exception cref="ObjectDisposedException">The circuit scope ended before submission began.</exception>
        public async Task<ErrorOr<Commit>> SubmitAsync(ChangeSet changes, string description)
        {
            Submission submission = null;
            var admission = await this.session.ExecuteAsync((context, token) =>
            {
                token.ThrowIfCancellationRequested();
                if (context.CurrentBranch is { } branch && context.Client is { } client)
                {
                    submission = new Submission(client, branch, changes, description);
                }

                return Task.CompletedTask;
            }).ConfigureAwait(false);

            if (admission.IsError)
            {
                return admission.Errors;
            }

            if (submission is null)
            {
                return Error.Validation(ErrorCodes.Validation, "Open a project and branch before submitting model edits.");
            }

            ObjectDisposedException.ThrowIf(!this.queue.Writer.TryWrite(submission), this);
            return await submission.Completion.Task.ConfigureAwait(false);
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

                return await this.session.MutateAsync<Commit>(async (context, admissionToken) =>
                {
                    if (!ReferenceEquals(submission.Client, context.Client) || context.CurrentBranch != submission.Target)
                    {
                        return Error.Conflict(ErrorCodes.Conflict, "The workspace changed before the model edits could be submitted.");
                    }

                    ObjectDisposedException.ThrowIf(!await this.queue.Writer.WaitToWriteAsync(admissionToken).ConfigureAwait(false), this);
                    admissionToken.ThrowIfCancellationRequested();
                    return await this.commits.CommitAsync(submission.Target.ProjectId, submission.Target.BranchId, submission.Changes, submission.Description,
                        CancellationToken.None).ConfigureAwait(false);
                }).ConfigureAwait(false);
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
        /// <param name="Client">The connection identity at admission, never used to send requests.</param>
        /// <param name="Target">The project and branch loaded at admission.</param>
        /// <param name="Changes">The caller-owned SDK change set.</param>
        /// <param name="Description">The commit description.</param>
        private sealed record Submission(IPsmApiClient Client, (Guid ProjectId, Guid BranchId) Target, ChangeSet Changes, string Description)
        {
            /// <summary>Delivers this action's result without running caller continuations on the queue reader.</summary>
            public TaskCompletionSource<ErrorOr<Commit>> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
