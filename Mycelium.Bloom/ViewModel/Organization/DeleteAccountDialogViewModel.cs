// ------------------------------------------------------------------------------------------------
// <copyright file="DeleteAccountDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Core.Organization;

    using ReactiveUI;

    /// <summary>
    /// Deletes the account of a member for good, once the email address of the account is typed.
    /// </summary>
    public sealed class DeleteAccountDialogViewModel : MemberDialogViewModelBase<Guid>, IDeleteAccountDialogViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DeleteAccountDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that deletes the account.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public DeleteAccountDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<DeleteAccountDialogViewModel> logger)
            : base(context, memberService, logger, "account deletion")
        {
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject, viewModel => viewModel.TypedEmail, (member, typed) => member is { CanManageAccess: true } && string.Equals(typed.Trim(), member.User.Email, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>
        /// Gets or sets the email address typed to confirm.
        /// </summary>
        public string TypedEmail
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Deletes the account of the member of the row.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the deleted account, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<Guid>> SendAsync(CancellationToken cancellationToken)
        {
            return this.MemberService.DeleteAccountAsync(this.OrganizationId, this.Subject.User.Id, cancellationToken);
        }

        /// <summary>
        /// Clears the email address typed for the previous account.
        /// </summary>
        protected override void Reset()
        {
            this.TypedEmail = string.Empty;
        }
    }
}
