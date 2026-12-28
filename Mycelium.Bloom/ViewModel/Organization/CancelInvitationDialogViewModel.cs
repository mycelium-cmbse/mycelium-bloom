// ------------------------------------------------------------------------------------------------
// <copyright file="CancelInvitationDialogViewModel.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core.Organization;

    using ReactiveUI;

    /// <summary>
    /// Cancels a pending invitation, so that the link it holds can no longer be used, and publishes the identifier of the
    /// cancelled invitation.
    /// </summary>
    public sealed class CancelInvitationDialogViewModel : FormDialogViewModelBase<InvitationRowViewModel, Guid>, ICancelInvitationDialogViewModel
    {
        /// <summary>
        /// Cancels the invitation.
        /// </summary>
        private readonly IOrganizationInvitationService invitationService;

        /// <summary>
        /// Initializes a new instance of the <see cref="CancelInvitationDialogViewModel" /> class.
        /// </summary>
        /// <param name="invitationService">The service that cancels the invitation.</param>
        /// <param name="logger">The logger that receives the failures and the refusals of the cancellation.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public CancelInvitationDialogViewModel(IOrganizationInvitationService invitationService, ILogger<CancelInvitationDialogViewModel> logger)
            : base(logger, "invitation cancellation")
        {
            ArgumentNullException.ThrowIfNull(invitationService);

            this.invitationService = invitationService;
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject).Select(invitation => invitation is not null));
        }

        /// <summary>
        /// Cancels the invitation of the row.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the cancelled invitation, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<Guid>> SendAsync(CancellationToken cancellationToken)
        {
            return this.invitationService.CancelInvitationAsync(this.Subject.Id, cancellationToken);
        }
    }
}
