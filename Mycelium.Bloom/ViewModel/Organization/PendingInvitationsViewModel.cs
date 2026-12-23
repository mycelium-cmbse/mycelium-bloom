// ------------------------------------------------------------------------------------------------
// <copyright file="PendingInvitationsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using DynamicData;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Loads the invitations of the organization of the page that are waiting for an answer, once, and holds them with the
    /// failure of the load, the dialog that invites a member and the actions on one invitation: send it again, or cancel it
    /// after a confirmation. One action runs at a time.
    /// </summary>
    public sealed partial class PendingInvitationsViewModel : ListLoadingViewModel<InvitationRowViewModel>, IPendingInvitationsViewModel
    {
        /// <summary>
        /// The error reported when an action on an invitation failed without an answer of the service.
        /// </summary>
        private static readonly Error ActionFailed = Error.Unexpected(ErrorCodes.Unavailable, "The action on the invitation failed.");

        /// <summary>
        /// The identifier of the organization whose invitations are listed.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Provides the invitations and runs the actions on them.
        /// </summary>
        private readonly IOrganizationInvitationService invitationService;

        /// <summary>
        /// Provides the current time, from which the sent and expiry times are told.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// Receives the failures and the refusals of the actions.
        /// </summary>
        private readonly ILogger<PendingInvitationsViewModel> logger;

        /// <summary>
        /// Cancels the running actions when the ViewModel is disposed.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// Derives the invitation being sent again from the busy invitation and the confirmation.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Guid?> resendingInvitationId;

        /// <summary>
        /// Initializes a new instance of the <see cref="PendingInvitationsViewModel" /> class and starts loading the invitations.
        /// </summary>
        /// <param name="context">The context of the organization whose invitations are shown, which is ready.</param>
        /// <param name="invitationService">The service that provides the invitations and runs the actions on them.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <param name="createInviteDialog">Creates the ViewModel of the dialog that invites a member.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument other than <paramref name="context" /> or <paramref name="logger" /> is <see langword="null" />.</exception>
        public PendingInvitationsViewModel(IOrganizationContextViewModel context, IOrganizationInvitationService invitationService, TimeProvider timeProvider, ILogger<PendingInvitationsViewModel> logger, Func<IInviteMemberDialogViewModel> createInviteDialog)
            : base("pending invitations", logger)
        {
            ArgumentNullException.ThrowIfNull(invitationService);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(createInviteDialog);

            this.organizationId = context.Organization.Id;
            this.invitationService = invitationService;
            this.timeProvider = timeProvider;
            this.logger = logger;
            this.Invite = createInviteDialog();

            var idle = this.WhenAnyValue(model => model.BusyInvitationId).Select(busy => busy is null);
            this.ResendCommand = ReactiveCommand.CreateFromTask<InvitationRowViewModel>(this.ResendAsync, idle);
            this.AskCancelCommand = ReactiveCommand.Create<InvitationRowViewModel>(row => this.InvitationToCancel = row, idle);
            this.ConfirmCancelCommand = ReactiveCommand.CreateFromTask(this.CancelAsync, idle);

            var commandFailures = Observable.Merge(this.ResendCommand.ThrownExceptions, this.AskCancelCommand.ThrownExceptions, this.ConfirmCancelCommand.ThrownExceptions).Subscribe(this.LogActionFailure);
            var canAct = this.AskCancelCommand.CanExecute.Subscribe(can => this.CanAct = can);
            this.resendingInvitationId = this.WhenAnyValue(model => model.InvitationToCancel, model => model.BusyInvitationId, (toCancel, busy) => toCancel is null ? busy : null).ToProperty(this, model => model.ResendingInvitationId, scheduler: ImmediateSequencer.Instance);
            var clearCancelErrors = this.WhenAnyValue(model => model.InvitationToCancel).Skip(1).Subscribe(_ => this.CancelErrors = []);

            this.Disposables.AddRange([this.Invite.Invited.Subscribe(this.ShowInvited), this.Invite, this.ResendCommand, this.AskCancelCommand, this.ConfirmCancelCommand, commandFailures, canAct, this.resendingInvitationId, clearCancelErrors, this.disposal]);
            this.BeginLoad();
        }

        /// <inheritdoc />
        public ISourceList<InvitationRowViewModel> Invitations => this.Source;

        /// <inheritdoc />
        public IInviteMemberDialogViewModel Invite { get; }

        /// <inheritdoc />
        public Guid? BusyInvitationId
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool CanAct
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public Guid? ResendingInvitationId => this.resendingInvitationId.Value;

        /// <inheritdoc />
        public InvitationRowViewModel InvitationToCancel
        {
            get;
            set
            {
                if (value is not null || this.BusyInvitationId is null)
                {
                    this.RaiseAndSetIfChanged(ref field, value);
                }
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<Error> CancelErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <inheritdoc />
        public IReadOnlyDictionary<Guid, Error> ResendErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = new Dictionary<Guid, Error>();

        /// <inheritdoc />
        public ReactiveCommand<InvitationRowViewModel, RxVoid> ResendCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<InvitationRowViewModel, RxVoid> AskCancelCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> ConfirmCancelCommand { get; }

        /// <summary>
        /// Gets the pending invitations of the organization as rows, the most recently sent first, told from one current time.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the load.</param>
        /// <returns>The rows, or the errors of the service.</returns>
        protected override async Task<ErrorOr<IReadOnlyList<InvitationRowViewModel>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            var result = await this.invitationService.GetPendingInvitationsAsync(this.organizationId, cancellationToken);
            var now = this.timeProvider.GetUtcNow();

            return result.Then(invitations => (IReadOnlyList<InvitationRowViewModel>)[.. invitations.Select(invitation => new InvitationRowViewModel(invitation, now))]);
        }

        /// <summary>
        /// Logs the failure of an action on a pending invitation.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "An action on a pending invitation failed.")]
        private partial void LogActionFailure(Exception exception);

        /// <summary>
        /// Logs the error code of a refused action on a pending invitation.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "An action on a pending invitation was refused: {Code}.")]
        private partial void LogActionError(string code);

        /// <summary>
        /// Shows an invitation sent through the dialog at the top of the block, when the block is shown.
        /// </summary>
        /// <param name="invitation">The sent invitation.</param>
        private void ShowInvited(InvitationSummary invitation)
        {
            if (!this.IsBusy && this.Errors.Count == 0)
            {
                this.Source.Insert(0, new InvitationRowViewModel(invitation, this.timeProvider.GetUtcNow()));
            }
        }

        /// <summary>
        /// Replaces the row of an invitation and moves it to the top, because a resent invitation is the most recently sent.
        /// </summary>
        /// <param name="id">The identifier of the invitation.</param>
        /// <param name="row">The new row.</param>
        private void ReplaceRow(Guid id, InvitationRowViewModel row)
        {
            this.Source.Edit(list =>
            {
                var index = list.ToList().FindIndex(current => current.Id == id);

                if (index >= 0)
                {
                    list.RemoveAt(index);
                    list.Insert(0, row);
                }
            });
        }

        /// <summary>
        /// Runs an action on one invitation while the other actions wait: on success shows its result; an invitation that no
        /// longer exists reloads the block and closes the confirmation; any other error or failure is handed to the caller.
        /// </summary>
        /// <typeparam name="TResult">The type of the result of the action.</typeparam>
        /// <param name="id">The identifier of the invitation.</param>
        /// <param name="action">Runs the action with the given token.</param>
        /// <param name="showSuccess">Shows the result of the action.</param>
        /// <param name="showFailure">Shows why the action failed.</param>
        /// <param name="cancellationToken">The token that cancels the action.</param>
        /// <returns>A task that completes when the result is shown.</returns>
        private async Task RunActionAsync<TResult>(Guid id, Func<CancellationToken, Task<ErrorOr<TResult>>> action, Action<TResult> showSuccess, Action<Error> showFailure, CancellationToken cancellationToken)
        {
            using var running = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.disposal.Token);
            this.BusyInvitationId = id;
            ErrorOr<TResult>? result = null;

            try
            {
                result = await action(running.Token);
            }
            catch (OperationCanceledException) when (running.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogActionFailure(exception);
            }
            finally
            {
                this.BusyInvitationId = null;
            }

            if (result is { IsError: false } done)
            {
                showSuccess(done.Value);
            }
            else if (result is { } missing && missing.FirstError.Type == ErrorType.NotFound)
            {
                this.InvitationToCancel = null;
                this.BeginLoad();
            }
            else
            {
                if (result is { } refusal)
                {
                    this.LogActionError(refusal.FirstError.Code);
                }

                showFailure(result is { } failed ? failed.FirstError : ActionFailed);
            }
        }

        /// <summary>
        /// Sends an invitation again; its row shows the new expiry, or keeps the reason when it failed.
        /// </summary>
        /// <param name="row">The row of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the result is shown.</returns>
        private Task ResendAsync(InvitationRowViewModel row, CancellationToken cancellationToken)
        {
            var id = row.Id;
            this.ResendErrors = new Dictionary<Guid, Error>();

            return this.RunActionAsync(id, token => this.invitationService.ResendInvitationAsync(id, token), renewed => this.ReplaceRow(id, new InvitationRowViewModel(renewed, this.timeProvider.GetUtcNow())), error => this.ResendErrors = new Dictionary<Guid, Error> { [id] = error }, cancellationToken);
        }

        /// <summary>
        /// Cancels the invitation of the confirmation; on success its row disappears and the confirmation closes.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the result is shown.</returns>
        private Task CancelAsync(CancellationToken cancellationToken)
        {
            if (this.InvitationToCancel is not { } row)
            {
                return Task.CompletedTask;
            }

            var id = row.Id;
            this.CancelErrors = [];

            return this.RunActionAsync(id, token => this.invitationService.CancelInvitationAsync(id, token), _ =>
            {
                this.InvitationToCancel = null;
                this.Source.Remove(row);
            }, error => this.CancelErrors = [error], cancellationToken);
        }
    }
}
