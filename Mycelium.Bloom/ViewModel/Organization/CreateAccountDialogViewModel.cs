// ------------------------------------------------------------------------------------------------
// <copyright file="CreateAccountDialogViewModel.cs" company="Starion Group S.A.">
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
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Creates a user account in the organization. The name and the email address are checked as they are typed; the service
    /// refuses an address that another account uses.
    /// </summary>
    public sealed class CreateAccountDialogViewModel : FormDialogViewModelBase<User>, ICreateAccountDialogViewModel
    {
        /// <summary>
        /// The service that creates the account.
        /// </summary>
        private readonly IOrganizationMemberService memberService;

        /// <summary>
        /// The identifier of the organization that the account joins.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// The error shown on the name field.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> nameError;

        /// <summary>
        /// The error shown on the email field.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> emailError;

        /// <summary>
        /// Initializes a new instance of the <see cref="CreateAccountDialogViewModel" /> class.
        /// </summary>
        /// <param name="context">The context of the organization of the page.</param>
        /// <param name="memberService">The service that creates the account.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public CreateAccountDialogViewModel(IOrganizationContextViewModel context, IOrganizationMemberService memberService, ILogger<CreateAccountDialogViewModel> logger)
            : base(logger, "account creation")
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(memberService);

            this.memberService = memberService;
            this.organizationId = context.Organization.Id;
            this.nameError = this.TypedFieldError(ErrorFields.Name, this.WhenAnyValue(viewModel => viewModel.Name), AccountErrors.CheckName).ToProperty(this, viewModel => viewModel.NameError, scheduler: ImmediateSequencer.Instance);
            this.emailError = this.TypedFieldError(ErrorFields.Email, this.WhenAnyValue(viewModel => viewModel.Email), CheckEmail).ToProperty(this, viewModel => viewModel.EmailError, scheduler: ImmediateSequencer.Instance);
            this.OpenCommand = this.CreateOpenCommand();
            this.Disposables.AddRange([this.nameError, this.emailError]);
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Name, viewModel => viewModel.Email, (name, email) => AccountErrors.CheckName(name.Trim()) is null && CheckEmail(email.Trim()) is null));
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
        /// Gets or sets the email address, which identifies the account.
        /// </summary>
        public string Email
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets the reason why the name is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        public Error? NameError => this.nameError.Value;

        /// <summary>
        /// Gets the reason why the email address is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        public Error? EmailError => this.emailError.Value;

        /// <summary>
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Creates the account with the trimmed name and email address.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The created account, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<User>> SendAsync(CancellationToken cancellationToken)
        {
            return this.memberService.CreateAccountAsync(this.organizationId, new CreateAccountRequest(this.Name.Trim(), this.Email.Trim()), cancellationToken);
        }

        /// <summary>
        /// Clears the name and the email address of the previous opening.
        /// </summary>
        protected override void Reset()
        {
            this.Name = string.Empty;
            this.Email = string.Empty;
        }

        /// <summary>
        /// Tells why a trimmed email address is not accepted.
        /// </summary>
        /// <param name="email">The trimmed email address.</param>
        /// <returns>The error, or <see langword="null" /> when the address is accepted.</returns>
        private static Error? CheckEmail(string email)
        {
            if (IdentityValidator.IsEmail(email))
            {
                return null;
            }

            return email.Length == 0 ? AccountErrors.EmailMissing : AccountErrors.EmailInvalid;
        }
    }
}
