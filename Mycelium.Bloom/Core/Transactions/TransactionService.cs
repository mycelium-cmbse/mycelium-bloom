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
    using System.Runtime.ExceptionServices;
    using System.Threading.Channels;

    using ErrorOr;

    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.SDK.REST;

    using ReactiveUI;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    /// <summary>Adds the active workspace target to SDK submissions without owning pending edits or model publication.</summary>
    public sealed class TransactionService : ReactiveObject, ITransactionService, IDisposable, IAsyncDisposable
    {
        /// <summary>The circuit session that owns the connection and loaded branch.</summary>
        private readonly ISessionService session;

        /// <summary>The opening that must still authorize the SDK target at admission.</summary>
        private readonly IWorkspaceProjectViewModel workspace;

        /// <summary>The SDK owner of commit construction and submission.</summary>
        private readonly ICommitService commits;

        /// <summary>The native counted queue consumed exclusively by the processing loop.</summary>
        private readonly Channel<Submission> queue = Channel.CreateUnbounded<Submission>();

        /// <summary>The lifetime of the single sequential processing loop.</summary>
        private readonly Task<ExceptionDispatchInfo> processing;

        /// <summary>Gets whether the reader is processing submissions.</summary>
        public bool IsCommitting
        {
            get;
            private set
            {
                if (field == value)
                {
                    return;
                }

                try
                {
                    this.RaisePropertyChanging(nameof(this.IsCommitting));
                }
                finally
                {
                    field = value;
                    this.RaisePropertyChanged(nameof(this.IsCommitting));
                }
            }
        }

        /// <summary>Creates a circuit-scoped submission boundary using existing context and SDK services.</summary>
        /// <param name="session">The same SDK session used for branch loading and commit submission.</param>
        /// <param name="workspace">The workspace borrowing the loaded model.</param>
        /// <param name="commits">The SDK commit service.</param>
        /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
        public TransactionService(ISessionService session, ICommitService commits, IWorkspaceProjectViewModel workspace)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.commits = commits ?? throw new ArgumentNullException(nameof(commits));
            this.workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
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
            ObjectDisposedException.ThrowIf(!await this.queue.Writer.WaitToWriteAsync().ConfigureAwait(false), this);
            Submission submission = null;
            var admission = await this.session.ExecuteAsync((context, token) =>
            {
                token.ThrowIfCancellationRequested();
                if (context.CurrentBranch is { } branch && context.Client is { } client && this.workspace.IsCurrent(context))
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

        /// <summary>Closes admission without waiting for the reader or reporting idle observer failures.</summary>
        public void Dispose()
        {
            this.CloseAdmission();
        }

        /// <summary>Closes admission and asynchronously waits for the processing loop to leave the SDK boundary.</summary>
        /// <remarks>
        /// This method reports the first idle observer failure only if it closes admission.
        /// After <see cref="Dispose" />, it only drains the reader; use <see cref="StopAsync" /> to observe the failure.
        /// </remarks>
        /// <returns>The completion of the reader.</returns>
        public async ValueTask DisposeAsync()
        {
            var ownsShutdown = this.CloseAdmission();
            var failure = await this.processing.ConfigureAwait(false);
            if (ownsShutdown)
            {
                failure?.Throw();
            }
        }

        /// <summary>Stops admission and asynchronously waits for accepted submissions to finish cleanup.</summary>
        /// <remarks>Reports the first idle observer failure after draining, even if another call already closed admission.</remarks>
        /// <returns>The completion of transaction cleanup without closing the shared SDK session.</returns>
        public async Task StopAsync()
        {
            this.CloseAdmission();
            var failure = await this.processing.ConfigureAwait(false);
            failure?.Throw();
        }

        /// <summary>Prevents further submissions without interrupting an admitted write.</summary>
        /// <returns>Whether this call initiated shutdown.</returns>
        private bool CloseAdmission()
        {
            return this.queue.Writer.TryComplete();
        }

        /// <summary>Processes submissions in order and reports idle notification failures separately from SDK outcomes.</summary>
        /// <returns>The first idle notification failure, if any, after delivering every submission's outcome.</returns>
        private async Task<ExceptionDispatchInfo> ProcessQueueAsync()
        {
            ExceptionDispatchInfo notificationFailure = null;
            await foreach (var submission in this.queue.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                ErrorOr<Commit> result = default;
                Exception failure = null;
                try
                {
                    this.IsCommitting = true;
                    result = await this.ProcessSubmissionAsync(submission).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                if (this.queue.Reader.Count == 0)
                {
                    try
                    {
                        this.IsCommitting = false;
                    }
                    catch (Exception exception)
                    {
                        notificationFailure ??= ExceptionDispatchInfo.Capture(exception);
                    }
                }

                if (failure is null)
                {
                    submission.Completion.TrySetResult(result);
                }
                else
                {
                    submission.Completion.TrySetException(failure);
                }
            }

            this.IsCommitting = false;
            return notificationFailure;
        }

        /// <summary>Submits one captured action after checking admission and the original workspace target.</summary>
        /// <param name="submission">The queued action whose target must still be current.</param>
        /// <returns>The SDK result or a conflict when the workspace changed.</returns>
        /// <exception cref="ObjectDisposedException">Admission closed before the SDK call began.</exception>
        private async Task<ErrorOr<Commit>> ProcessSubmissionAsync(Submission submission)
        {
            ObjectDisposedException.ThrowIf(!await this.queue.Writer.WaitToWriteAsync().ConfigureAwait(false), this);

            var stopped = false;
            var result = await this.session.MutateAsync<Commit>(async (context, admissionToken) =>
            {
                var sameTarget = ReferenceEquals(submission.Client, context.Client) && context.CurrentBranch == submission.Target;
                if (!await this.queue.Writer.WaitToWriteAsync(CancellationToken.None).ConfigureAwait(false))
                {
                    stopped = true;
                    return default;
                }

                if (!sameTarget || !this.workspace.IsCurrent(context))
                {
                    return Error.Conflict(ErrorCodes.Conflict, "The workspace changed before the model edits could be submitted.");
                }

                admissionToken.ThrowIfCancellationRequested();
                return await this.commits.CommitAsync(submission.Target.ProjectId, submission.Target.BranchId, submission.Changes, submission.Description,
                    CancellationToken.None).ConfigureAwait(false);
            }).ConfigureAwait(false);
            ObjectDisposedException.ThrowIf(stopped, this);
            return result;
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
