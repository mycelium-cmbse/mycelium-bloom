// ------------------------------------------------------------------------------------------------
// <copyright file="MemberDialogViewModelBase{TResult}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.Bloom.Core.Organization;

    /// <summary>
    /// Holds what every dialog that acts on a member shares: the organization of the page and the service that acts on its
    /// members. A derived dialog supplies its rule, its request and its inputs.
    /// </summary>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public abstract class MemberDialogViewModelBase<TResult> : FormDialogViewModelBase<MemberRowViewModel, TResult>, IMemberDialogViewModel<TResult>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MemberDialogViewModelBase{TResult}" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that acts on the members.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <param name="action">The name of the action in the words of the logs, such as "role change".</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="action" /> is empty or white space.</exception>
        protected MemberDialogViewModelBase(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger logger, string action)
            : base(logger, action)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(memberService);

            this.MemberService = memberService;
            this.OrganizationId = context.Organization.Id;
            this.OrganizationName = context.Organization.Name;
        }

        /// <summary>
        /// Gets the name of the organization that the person is a member of.
        /// </summary>
        public string OrganizationName { get; }

        /// <summary>
        /// Gets the service that acts on the members.
        /// </summary>
        protected IOrganizationMemberService MemberService { get; }

        /// <summary>
        /// Gets the identifier of the organization whose member the dialog acts on.
        /// </summary>
        protected Guid OrganizationId { get; }
    }
}
