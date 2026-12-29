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
    /// failure of the load, the dialog that invites a member, the resend of one invitation and the confirmation that cancels
    /// one. A resend and a cancellation never run together.
    /// </summary>
    public sealed partial class PendingInvitationsViewModel : ListLoadingViewModel<InvitationRowViewModel, Guid>, IPendingInvitationsViewModel
    {
        /// <summary>
        /// The error shown on a row when its invitation could not be sent again without an answer of the service.
        /// </summary>
        private static readonly Error ResendFailed = Error.Unexpected(ErrorCodes.Unavailable, "The invitation could not be sent again. Try again later.");

        /// <summary>
        /// The identifier of the organization whose invitations are listed.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Provides the invitations and sends one again.
        /// </summary>
        private readonly IOrganizationInvitationService invitationService;

        /// <summary>
        /// Provides the current time, from which the sent and expiry times are told.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// Receives the failures and the refusals of a resend.
        /// </summary>
        private readonly ILogger<PendingInvitationsViewModel> logger;

        /// <summary>
        /// Cancels a running resend when the ViewModel is disposed.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// Derives whether a resend or a cancellation can start from the rules of both commands.
        /// </summary>
        private readonly ObservableAsPropertyHelper<bool> canAct;

        /// <summary>
        /// Initializes a new instance of the <see cref="PendingInvitationsViewModel" /> class and starts loading the invitations.
        /// </summary>
        /// <param name="context">The context of the organization whose invitations are shown, which is ready.</param>
        /// <param name="invitationService">The service that provides the invitations and sends one again.</param>
        /// <param name="timeProvider">The provider of the current time.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <param name="createInviteDialog">Creates the dialog that invites a member.</param>
        /// <param name="createCancelDialog">Creates the confirmation that cancels an invitation.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public PendingInvitationsViewModel(IOrganizationContextViewModel context, IOrganizationInvitationService invitationService, TimeProvider timeProvider, ILogger<PendingInvitationsViewModel> logger, Func<IInviteMemberDialogViewModel> createInviteDialog, Func<ICancelInvitationDialogViewModel> createCancelDialog)
            : base("pending invitations", logger, row => row.Id)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(invitationService);
            ArgumentNullException.ThrowIfNull(timeProvider);

            this.organizationId = context.Organization.Id;
            this.invitationService = invitationService;
            this.timeProvider = timeProvider;
            this.logger = logger;
            this.Invite = this.AttachDialog<IInviteMemberDialogViewModel, InvitationSummary>(createInviteDialog, this.ShowInvited);
            this.Cancel = this.AttachDialog<ICancelInvitationDialogViewModel, Guid>(createCancelDialog, this.RemoveRow);

            this.ResendCommand = ReactiveCommand.CreateFromTask<InvitationRowViewModel>(this.ResendAsync, this.Cancel.WhenAnyValue(dialog => dialog.IsOpen, isOpen => !isOpen));
            this.AskCancelCommand = ReactiveCommand.CreateFromObservable<InvitationRowViewModel, RxVoid>(row => this.Cancel.OpenCommand.Execute(row), this.ResendCommand.IsExecuting.Select(resending => !resending));
            this.canAct = this.ResendCommand.CanExecute.CombineLatest(this.AskCancelCommand.CanExecute, (canResend, canCancel) => canResend && canCancel).ToProperty(this, viewModel => viewModel.CanAct, scheduler: ImmediateSequencer.Instance);
            var failures = this.ResendCommand.ThrownExceptions.Merge(this.AskCancelCommand.ThrownExceptions).Subscribe(this.LogActionFailure);
            var cancelledGone = this.Cancel.WhenAnyValue(dialog => dialog.DialogError, dialog => dialog.IsBusy, (error, busy) => !busy && error is { Type: ErrorType.NotFound }).Where(gone => gone).Subscribe(_ => this.CloseAndReload());

            this.Disposables.AddRange([this.ResendCommand, this.AskCancelCommand, this.canAct, failures, cancelledGone, this.disposal]);
            this.BeginLoad();
        }

        /// <summary>
        /// Gets the pending invitations, which the dialog that invites a member can add to, so that an invitation sent joins the
        /// list without a new request.
        /// </summary>
        public ISourceList<InvitationRowViewModel> Invitations => this.Source;

        /// <summary>
        /// Gets the dialog that invites a member.
        /// </summary>
        public IInviteMemberDialogViewModel Invite { get; }

        /// <summary>
        /// Gets the confirmation that cancels an invitation.
        /// </summary>
        public ICancelInvitationDialogViewModel Cancel { get; }

        /// <summary>
        /// Gets the identifier of the invitation that is being sent again, or <see langword="null" /> when no invitation is resent.
        /// </summary>
        public Guid? ResendingInvitationId
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether a resend or a cancellation can start, which is false while one of them runs.
        /// </summary>
        public bool CanAct => this.canAct.Value;

        /// <summary>
        /// Gets why the invitation that was sent again failed, by identifier of the invitation, or an empty dictionary.
        /// </summary>
        public IReadOnlyDictionary<Guid, Error> ResendErrors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = new Dictionary<Guid, Error>();

        /// <summary>
        /// Gets the command that sends an invitation again with a new expiry; it waits while the cancel confirmation is open.
        /// </summary>
        public ReactiveCommand<InvitationRowViewModel, RxVoid> ResendCommand { get; }

        /// <summary>
        /// Gets the command that opens the confirmation that cancels an invitation; it waits while an invitation is sent again.
        /// </summary>
        public ReactiveCommand<InvitationRowViewModel, RxVoid> AskCancelCommand { get; }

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
        /// Logs the error code of a refused resend.
        /// </summary>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The resend of a pending invitation was refused: {Code}.")]
        private partial void LogResendRefusal(string code);

        /// <summary>
        /// Shows an invitation sent through the dialog at the top of the block, when the block is shown.
        /// </summary>
        /// <param name="invitation">The sent invitation.</param>
        private void ShowInvited(InvitationSummary invitation)
        {
            this.InsertLoadedRow(new InvitationRowViewModel(invitation, this.timeProvider.GetUtcNow()));
        }

        /// <summary>
        /// Closes the confirmation of an invitation that is no longer pending, accepted or expired elsewhere, and loads the
        /// list again so that its row leaves.
        /// </summary>
        private void CloseAndReload()
        {
            this.Cancel.CloseCommand.Execute().Subscribe();
            this.BeginLoad();
        }

        /// <summary>
        /// Sends an invitation again: its row moves to the top with the new expiry, or keeps the reason when it failed. An
        /// invitation that is no longer pending loads the list again, and a resend that the disposal stopped shows nothing.
        /// </summary>
        /// <param name="row">The row of the invitation.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the result is shown.</returns>
        private async Task ResendAsync(InvitationRowViewModel row, CancellationToken cancellationToken)
        {
            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.disposal.Token);
            this.ResendErrors = new Dictionary<Guid, Error>();
            this.ResendingInvitationId = row.Id;
            ErrorOr<InvitationSummary> result;

            try
            {
                result = await this.invitationService.ResendInvitationAsync(row.Id, request.Token);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogActionFailure(exception);
                result = ResendFailed;
            }
            finally
            {
                this.ResendingInvitationId = null;
            }

            if (request.IsCancellationRequested)
            {
                return;
            }

            if (result.IsError)
            {
                this.LogResendRefusal(result.FirstError.Code);

                if (result.FirstError.Type == ErrorType.NotFound)
                {
                    this.BeginLoad();
                    return;
                }

                this.ResendErrors = new Dictionary<Guid, Error> { [row.Id] = result.FirstError };
                return;
            }

            this.RemoveRow(row.Id);
            this.InsertLoadedRow(new InvitationRowViewModel(result.Value, this.timeProvider.GetUtcNow()));
        }
    }
}
