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

    using Microsoft.Extensions.Logging;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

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
        /// The service that gives the lifetime of an invitation.
        /// </summary>
        private readonly IOrganizationSettingsService settingsService;

        /// <summary>
        /// The logger that receives a failure to read the lifetime of an invitation.
        /// </summary>
        private readonly ILogger<InviteMemberDialogViewModel> logger;

        /// <summary>
        /// The identifier of the organization that receives the invitation.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// The number of days during which an invitation can be accepted, once read.
        /// </summary>
        private readonly ObservableAsPropertyHelper<int?> invitationLifetimeDays;

        /// <summary>
        /// The error shown on the identity field.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> identityError;

        /// <summary>
        /// A value indicating whether the person has typed in the identity field since the dialog opened.
        /// </summary>
        private bool identityTouched;

        /// <summary>
        /// Initializes a new instance of the <see cref="InviteMemberDialogViewModel" /> class and reads the lifetime of an
        /// invitation from the organization settings.
        /// </summary>
        /// <param name="context">The context of the organization page.</param>
        /// <param name="invitationService">The service that sends the invitation.</param>
        /// <param name="settingsService">The service that gives the lifetime of an invitation.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public InviteMemberDialogViewModel(IOrganizationContextViewModel context, IOrganizationInvitationService invitationService, IOrganizationSettingsService settingsService, ILogger<InviteMemberDialogViewModel> logger)
            : base(logger, "invitation")
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(invitationService);
            ArgumentNullException.ThrowIfNull(settingsService);

            this.invitationService = invitationService;
            this.settingsService = settingsService;
            this.logger = logger;
            this.organizationId = context.Organization.Id;
            var typed = this.WhenAnyValue(viewModel => viewModel.Identity);
            this.identityError = this.FieldError(ErrorFields.Identity, typed).CombineLatest(typed, (refusal, identity) => refusal ?? this.CheckIdentity(identity)).ToProperty(this, viewModel => viewModel.IdentityError, scheduler: ImmediateSequencer.Instance);
            this.invitationLifetimeDays = Observable.FromAsync(this.ReadLifetimeDaysAsync).ToProperty(this, viewModel => viewModel.InvitationLifetimeDays, scheduler: ImmediateSequencer.Instance);
            this.OpenCommand = this.CreateOpenCommand();
            this.Disposables.AddRange([this.identityError, this.invitationLifetimeDays]);
            this.InitializeCommands(typed.Select(identity => IdentityValidator.IsEmailOrUsername(identity.Trim())));
        }

        /// <summary>
        /// Gets the number of days during which an invitation can be accepted, from the organization settings, or
        /// <see langword="null" /> while they are read or when they could not be read.
        /// </summary>
        public int? InvitationLifetimeDays => this.invitationLifetimeDays.Value;

        /// <summary>
        /// Gets or sets the email address or the username of the person to invite.
        /// </summary>
        public string Identity
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets or sets the message that goes with the invitation, possibly empty.
        /// </summary>
        public string Message
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets the reason why the identity is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        public Error? IdentityError => this.identityError.Value;

        /// <summary>
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Sends the invitation with the trimmed identity and message.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The invitation sent, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<InvitationSummary>> SendAsync(CancellationToken cancellationToken)
        {
            return this.invitationService.InviteMemberAsync(this.organizationId, new InviteMemberRequest(this.Identity.Trim(), this.Message.Trim()), cancellationToken);
        }

        /// <summary>
        /// Clears the identity and the message of the previous opening, so that no check shows before the person types.
        /// </summary>
        protected override void Reset()
        {
            this.identityTouched = false;
            this.Identity = string.Empty;
            this.Message = string.Empty;
        }

        /// <summary>
        /// Logs that the lifetime of an invitation could not be read.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The invitation lifetime could not be read; the dialog shows no number of days.")]
        private partial void LogSettingsFailure(Exception exception);

        /// <summary>
        /// Logs that the organization settings were refused.
        /// </summary>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The organization settings were refused: {Code}; the dialog shows no number of days.")]
        private partial void LogSettingsError(string code);

        /// <summary>
        /// Tells why the identity typed is not valid, once the person has started typing.
        /// </summary>
        /// <param name="identity">The identity typed.</param>
        /// <returns>The error of the identity, or <see langword="null" /> while it is valid or untouched.</returns>
        private Error? CheckIdentity(string identity)
        {
            var trimmed = identity.Trim();
            this.identityTouched |= identity.Length > 0;

            if (!this.identityTouched || IdentityValidator.IsEmailOrUsername(trimmed))
            {
                return null;
            }

            return trimmed.Length == 0 ? InvitationErrors.IdentityMissing : InvitationErrors.IdentityInvalid;
        }

        /// <summary>
        /// Reads the number of days during which an invitation can be accepted; a refusal or a failure leaves it unknown, since
        /// the dialog can still send the invitation.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the read when the dialog is disposed.</param>
        /// <returns>The number of days, or <see langword="null" />.</returns>
        private async Task<int?> ReadLifetimeDaysAsync(CancellationToken cancellationToken)
        {
            try
            {
                var settings = await this.settingsService.GetSettingsAsync(this.organizationId, cancellationToken);

                if (!settings.IsError)
                {
                    return settings.Value.InvitationLifetime.Days;
                }

                this.LogSettingsError(settings.FirstError.Code);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                this.LogSettingsFailure(exception);
            }

            return null;
        }
    }
}
