// ------------------------------------------------------------------------------------------------
// <copyright file="ChangeMemberRoleDialogViewModel.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    /// <summary>
    /// Gives an Organization Administrator or an Organization Member the other organization role and tells who listens which
    /// member it is, with the new role. A refusal keeps the dialog open with the message of the service; a conflict, such as
    /// the rule that keeps the last administrator, also puts the role back to the current one.
    /// </summary>
    public sealed class ChangeMemberRoleDialogViewModel : FormDialogViewModelBase<MemberRowViewModel, OrganizationMember>, IChangeMemberRoleDialogViewModel
    {
        /// <summary>
        /// Gives the role.
        /// </summary>
        private readonly IOrganizationMemberService memberService;

        /// <summary>
        /// The identifier of the organization whose member changes.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// Initializes a new instance of the <see cref="ChangeMemberRoleDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that gives the role.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public ChangeMemberRoleDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<ChangeMemberRoleDialogViewModel> logger)
            : base(logger, "role change")
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(memberService);

            this.memberService = memberService;
            this.organizationId = context.Organization.Id;
            this.OrganizationName = context.Organization.Name;
            this.Disposables.Add(this.WhenAnyValue(viewModel => viewModel.Errors).Where(errors => errors.Any(error => error.Type == ErrorType.Conflict)).Subscribe(_ => this.Reset()));
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject, viewModel => viewModel.Role, (member, role) => member is { CanChangeRole: true } && member.Role != role));
        }

        /// <summary>
        /// Gets the name of the organization, in which the role holds.
        /// </summary>
        public string OrganizationName { get; }

        /// <summary>
        /// Gets or sets the role to give.
        /// </summary>
        public OrganizationMembershipRole Role
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gives the role to the member.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The membership with the new role, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<OrganizationMember>> SendAsync(CancellationToken cancellationToken)
        {
            return this.memberService.ChangeRoleAsync(this.organizationId, this.Subject.User.Id, this.Role, cancellationToken);
        }

        /// <summary>
        /// Starts from the current role of the member.
        /// </summary>
        protected override void Reset()
        {
            this.Role = this.Subject?.Role ?? OrganizationMembershipRole.Member;
        }
    }
}
