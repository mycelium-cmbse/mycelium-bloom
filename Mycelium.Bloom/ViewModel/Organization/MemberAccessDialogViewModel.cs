// ------------------------------------------------------------------------------------------------
// <copyright file="MemberAccessDialogViewModel.cs" company="Starion Group S.A.">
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
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    /// <summary>
    /// Deactivates an active member or reactivates a deactivated one: the status of the row decides which.
    /// </summary>
    public sealed class MemberAccessDialogViewModel : MemberDialogViewModelBase<User>, IMemberAccessDialogViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MemberAccessDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that changes the access.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public MemberAccessDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<MemberAccessDialogViewModel> logger)
            : base(context, memberService, logger, "access change")
        {
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject).Select(member => member is { CanDeactivate: true } or { CanReactivate: true }));
        }

        /// <summary>
        /// Gets a value indicating whether the dialog gives the access back instead of taking it away.
        /// </summary>
        public bool IsReactivation => this.Subject is { CanReactivate: true };

        /// <summary>
        /// Reactivates the member when they are deactivated, or deactivates them.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The member in their new state, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<User>> SendAsync(CancellationToken cancellationToken)
        {
            return this.IsReactivation ? this.MemberService.ReactivateMemberAsync(this.OrganizationId, this.Subject.User.Id, cancellationToken) : this.MemberService.DeactivateMemberAsync(this.OrganizationId, this.Subject.User.Id, cancellationToken);
        }
    }
}
