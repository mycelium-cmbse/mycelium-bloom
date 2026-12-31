// ------------------------------------------------------------------------------------------------
// <copyright file="EditAccountDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    /// <summary>
    /// Changes the display name of an account, once it is neither empty nor the current one.
    /// </summary>
    public sealed class EditAccountDialogViewModel : MemberDialogViewModelBase<User>, IEditAccountDialogViewModel
    {
        /// <summary>
        /// The error shown on the name field.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> nameError;

        /// <summary>
        /// Initializes a new instance of the <see cref="EditAccountDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that updates the account.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public EditAccountDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<EditAccountDialogViewModel> logger)
            : base(context, memberService, logger, "account update")
        {
            this.nameError = this.TypedFieldError(ErrorFields.Name, this.WhenAnyValue(viewModel => viewModel.Name), AccountErrors.CheckName).ToProperty(this, viewModel => viewModel.NameError, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.nameError);
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Subject, viewModel => viewModel.Name, (member, name) => member is { CanEditAccount: true } && AccountErrors.CheckName(name.Trim()) is null && name.Trim() != member.User.UserName));
        }

        /// <summary>
        /// Gets or sets the display name of the person.
        /// </summary>
        public string Name
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets the reason why the name is refused, or <see langword="null" />.
        /// </summary>
        public Error? NameError => this.nameError.Value;

        /// <summary>
        /// Gives the account the trimmed name.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The renamed account, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<User>> SendAsync(CancellationToken cancellationToken)
        {
            return this.MemberService.UpdateAccountAsync(this.OrganizationId, this.Subject.User.Id, this.Name.Trim(), cancellationToken);
        }

        /// <summary>
        /// Starts from the current name of the account.
        /// </summary>
        protected override void Reset()
        {
            this.Name = this.Subject?.User.UserName;
        }
    }
}
