// ------------------------------------------------------------------------------------------------
// <copyright file="RemoveMemberDialogViewModel.cs" company="Starion Group S.A.">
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
    /// Removes a member from the organization; their account keeps existing.
    /// </summary>
    public sealed class RemoveMemberDialogViewModel : MemberDialogViewModelBase<Guid>, IRemoveMemberDialogViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RemoveMemberDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that removes the member.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public RemoveMemberDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<RemoveMemberDialogViewModel> logger)
            : base(context, memberService, logger, "member removal")
        {
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject).Select(member => member is { CanManageAccess: true }));
        }

        /// <summary>
        /// Removes the member of the row.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The identifier of the removed member, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<Guid>> SendAsync(CancellationToken cancellationToken)
        {
            return this.MemberService.RemoveMemberAsync(this.OrganizationId, this.Subject.User.Id, cancellationToken);
        }
    }
}
