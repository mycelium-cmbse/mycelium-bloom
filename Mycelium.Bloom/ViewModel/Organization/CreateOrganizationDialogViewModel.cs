// ------------------------------------------------------------------------------------------------
// <copyright file="CreateOrganizationDialogViewModel.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Drives the dialog that creates an organization. It proposes the slug from the name until the person types one, checks the
    /// format of the slug as it is typed, and leaves to the service whether the slug is free.
    /// </summary>
    public sealed class CreateOrganizationDialogViewModel : FormDialogViewModelBase<AccountOrganization>, ICreateOrganizationDialogViewModel
    {
        /// <summary>
        /// The service that creates the organization.
        /// </summary>
        private readonly IAccountOrganizationService organizationService;

        /// <summary>
        /// Holds why the slug is refused.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> slugError;

        /// <summary>
        /// A value indicating whether the slug follows the name, which it does until the person types a slug.
        /// </summary>
        private bool slugFollowsName = true;

        /// <summary>
        /// Initializes a new instance of the <see cref="CreateOrganizationDialogViewModel" /> class.
        /// </summary>
        /// <param name="organizationService">The service that creates the organization.</param>
        /// <param name="logger">The logger that receives the failures and the refusals.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public CreateOrganizationDialogViewModel(IAccountOrganizationService organizationService, ILogger<CreateOrganizationDialogViewModel> logger)
            : base(logger, "organization creation")
        {
            ArgumentNullException.ThrowIfNull(organizationService);

            this.organizationService = organizationService;
            var typedSlug = this.WhenAnyValue(viewModel => viewModel.Slug);
            this.slugError = this.FieldError(ErrorFields.Slug, typedSlug).CombineLatest(typedSlug, (refusal, slug) => refusal ?? CheckFormat(slug)).ToProperty(this, viewModel => viewModel.SlugError, scheduler: ImmediateSequencer.Instance);
            this.OpenCommand = this.CreateOpenCommand();
            this.Disposables.Add(this.slugError);
            this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Name, viewModel => viewModel.Slug, (name, slug) => !string.IsNullOrWhiteSpace(name) && WithoutLastDash(slug).Length > 0 && CheckFormat(slug) is null));
        }

        /// <summary>
        /// Gets or sets the name of the organization, from which the slug is proposed until the slug is typed.
        /// </summary>
        public string Name
        {
            get;
            set
            {
                this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);

                if (this.slugFollowsName)
                {
                    this.Slug = this.Name.ToSlug(OrganizationRoutes.MaxSlugLength);
                    this.slugFollowsName = true;
                }
            }
        } = string.Empty;

        /// <summary>
        /// Gets or sets the slug of the organization. A slug that is typed stops the proposal, and an emptied one brings it back
        /// with the next change of the name.
        /// </summary>
        public string Slug
        {
            get;
            set
            {
                this.slugFollowsName = string.IsNullOrEmpty(value);
                this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
            }
        } = string.Empty;

        /// <summary>
        /// Gets or sets the description of the organization, possibly empty.
        /// </summary>
        public string Description
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value ?? string.Empty);
        } = string.Empty;

        /// <summary>
        /// Gets why the slug is refused, by its format or by the service, or <see langword="null" />.
        /// </summary>
        public Error? SlugError => this.slugError.Value;

        /// <summary>
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Creates the organization with the values typed, the name and the description trimmed.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The created organization, or the errors that tell why it was refused.</returns>
        protected override Task<ErrorOr<AccountOrganization>> SendAsync(CancellationToken cancellationToken)
        {
            return this.organizationService.CreateOrganizationAsync(new CreateOrganizationRequest(this.Name.Trim(), WithoutLastDash(this.Slug), this.Description.Trim()), cancellationToken);
        }

        /// <summary>
        /// Clears the values of the previous opening; the emptied slug follows the name again.
        /// </summary>
        protected override void Reset()
        {
            this.Slug = string.Empty;
            this.Name = string.Empty;
            this.Description = string.Empty;
        }

        /// <summary>
        /// Drops the dash that a person has just typed between two words, so that it is neither refused nor sent.
        /// </summary>
        /// <param name="slug">The slug typed.</param>
        /// <returns>The slug without one dash at its end.</returns>
        private static string WithoutLastDash(string slug)
        {
            return slug.EndsWith('-') ? slug[..^1] : slug;
        }

        /// <summary>
        /// Checks that a slug can designate an organization in an address. An empty slug is only incomplete, not refused.
        /// </summary>
        /// <param name="slug">The slug typed.</param>
        /// <returns>The error, or <see langword="null" />.</returns>
        private static Error? CheckFormat(string slug)
        {
            var complete = WithoutLastDash(slug);

            return complete == complete.ToSlug(OrganizationRoutes.MaxSlugLength) ? null : OrganizationErrors.SlugInvalid;
        }
    }
}
