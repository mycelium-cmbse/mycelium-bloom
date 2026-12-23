// ------------------------------------------------------------------------------------------------
// <copyright file="InviteMemberDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using ErrorOr;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Drives the dialog that invites a person to the organization as an Organization Member. The identity is checked as it is
    /// typed, once the person has started typing; the service refuses a person who is already a member or already invited.
    /// </summary>
    public sealed partial class InviteMemberDialogViewModel : FormDialogViewModelBase<InvitationSummary>, IInviteMemberDialogViewModel
    {
        /// <summary>
        /// The service that sends the invitation.
        /// </summary>
        private readonly IOrganizationInvitationService invitationService;

        /// <summary>
        /// The logger that receives the failures and the refusals.
        /// </summary>
        private readonly ILogger<InviteMemberDialogViewModel> logger;

        /// <summary>
        /// The identifier of the organization that receives the invitation.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// A value indicating whether the person has typed in the identity field since the dialog opened.
        /// </summary>
        private bool identityTouched;

        /// <summary>
        /// Initializes a new instance of the <see cref="InviteMemberDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization page.</param>
        /// <param name="invitationService">The service that sends the invitation.</param>
        /// <param name="options">The organization options, which give the lifetime of an invitation.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument other than <paramref name="context" /> is <see langword="null" />.</exception>
        public InviteMemberDialogViewModel(IOrganizationContextViewModel context, IOrganizationInvitationService invitationService, IOptions<OrganizationOptions> options, ILogger<InviteMemberDialogViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(invitationService);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(logger);

            this.invitationService = invitationService;
            this.logger = logger;
            this.organizationId = context.Organization.Id;
            this.InvitationLifetimeDays = options.Value.InvitationLifetime.Days;

            this.OpenCommand = ReactiveCommand.Create(this.Open);
            this.SendCommand = ReactiveCommand.CreateFromTask(this.SendAsync, this.WhenAnyValue(model => model.Identity, model => model.IsBusy, (identity, busy) => IdentityValidator.IsEmailOrUsername(identity.Trim()) && !busy));

            this.Disposables.AddRange([this.OpenCommand, this.SendCommand]);
            this.Disposables.Add(this.SendCommand.CanExecute.Subscribe(canSend => this.CanSend = canSend));
            this.Disposables.Add(this.WhenAnyValue(model => model.Identity).Skip(1).Subscribe(_ => this.ClearIdentityRefusal()));
            this.Disposables.Add(this.WhenAnyValue(model => model.Identity, model => model.Errors).Subscribe(this.ShowIdentityError));
            this.Disposables.Add(Observable.Merge(this.OpenCommand.ThrownExceptions, this.SendCommand.ThrownExceptions).Subscribe(this.LogCommandFailure));
        }

        /// <inheritdoc />
        public int InvitationLifetimeDays { get; }

        /// <inheritdoc />
        public string Identity
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <inheritdoc />
        public string Message
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <inheritdoc />
        public Error? IdentityError
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public bool CanSend
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public IObservable<InvitationSummary> Invited => this.Results;

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <inheritdoc />
        public ReactiveCommand<RxVoid, RxVoid> SendCommand { get; }

        /// <inheritdoc />
        protected override bool CanSubmit => true;

        /// <inheritdoc />
        protected override bool IsShownAtField(Error error)
        {
            return error.Field == ErrorFields.Identity;
        }

        /// <inheritdoc />
        protected override void HandleRefusal(Error error)
        {
            this.LogSendError(error.Code);
        }

        /// <summary>
        /// Logs the failure to send the invitation.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The invitation could not be sent.")]
        private partial void LogSendFailure(Exception exception);

        /// <summary>
        /// Logs a refusal of the invitation.
        /// </summary>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The invitation was refused: {Code}.")]
        private partial void LogSendError(string code);

        /// <summary>
        /// Logs the failure of a command of the dialog.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "A command of the invite member dialog failed.")]
        private partial void LogCommandFailure(Exception exception);

        /// <summary>
        /// Resets the values and opens the dialog.
        /// </summary>
        private void Open()
        {
            this.Identity = string.Empty;
            this.Message = string.Empty;
            this.identityTouched = false;
            this.IdentityError = null;
            this.Errors = [];
            this.IsOpen = true;
        }

        /// <summary>
        /// Shows on the identity field the refusal of the service about it, else, once the person has started typing, why the
        /// identity typed is not valid.
        /// </summary>
        /// <param name="state">The identity typed and the errors of the last request.</param>
        private void ShowIdentityError((string Identity, IReadOnlyList<Error> Errors) state)
        {
            var trimmed = state.Identity.Trim();
            this.identityTouched |= state.Identity.Length > 0;

            if (state.Errors.FirstOrDefault(error => error.Field == ErrorFields.Identity) is { Code: not null } refusal)
            {
                this.IdentityError = refusal;
            }
            else if (!this.identityTouched || IdentityValidator.IsEmailOrUsername(trimmed))
            {
                this.IdentityError = null;
            }
            else
            {
                this.IdentityError = trimmed.Length == 0 ? InvitationErrors.IdentityMissing : InvitationErrors.IdentityInvalid;
            }
        }

        /// <summary>
        /// Removes the refusal that belongs to the identity field once the identity changes.
        /// </summary>
        private void ClearIdentityRefusal()
        {
            if (this.Errors.Any(error => error.Field == ErrorFields.Identity))
            {
                this.Errors = [.. this.Errors.Where(error => error.Field != ErrorFields.Identity)];
            }
        }

        /// <summary>
        /// Sends the invitation and closes the dialog, or keeps the refusal in the errors.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the answer is shown.</returns>
        private Task SendAsync(CancellationToken cancellationToken)
        {
            var request = new InviteMemberRequest(this.Identity.Trim(), this.Message.Trim());

            return this.SubmitAsync(token => this.invitationService.InviteMemberAsync(this.organizationId, request, token), this.LogSendFailure, cancellationToken);
        }
    }
}
