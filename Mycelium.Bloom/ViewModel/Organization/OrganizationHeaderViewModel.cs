// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationHeaderViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using Organization = Mycelium.SDK.POCO.Organization;

    /// <summary>
    /// Derives the header of the account, organization and installation administration pages from the organization context.
    /// </summary>
    public sealed class OrganizationHeaderViewModel : DisposableViewModel, IOrganizationHeaderViewModel
    {
        /// <summary>
        /// The entries of the account menu, which do not depend on the organization.
        /// </summary>
        private static readonly ActionMenuItem[] AccountItems =
            [new() { Id = OrganizationRoutes.AccountPath, Label = "Your profile", Icon = "user" }];

        /// <summary>
        /// The entries of the account menu that only an Installation Administrator sees.
        /// </summary>
        private static readonly ActionMenuItem[] InstallationItems =
            [new() { Id = OrganizationRoutes.GetInstallationPath(InstallationSection.Organizations), Label = "Installation administration", Icon = "shield" }];

        /// <summary>
        /// The pages of an organization, in the order of the menu.
        /// </summary>
        private static readonly SectionDescriptor<OrganizationSection>[] Sections =
        [
            new(OrganizationSection.Overview, "Overview", "layout-dashboard"),
            new(OrganizationSection.Projects, "Projects", "folder"),
            new(OrganizationSection.Members, "Members", "users"),
            new(OrganizationSection.Settings, "Settings", "settings")
        ];

        /// <summary>
        /// The pages of the installation administration, in the order of the menu.
        /// </summary>
        private static readonly SectionDescriptor<InstallationSection>[] InstallationSections =
        [
            new(InstallationSection.Organizations, "Organizations", "building-2"),
            new(InstallationSection.Users, "Users", "users")
        ];

        /// <summary>
        /// Observes the presentation derived from the organization context.
        /// </summary>
        private readonly ObservableAsPropertyHelper<OrganizationHeaderPresentation> presentation;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrganizationHeaderViewModel" /> class.
        /// </summary>
        /// <param name="context">The organization context that the header follows.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="context" /> is <see langword="null" />.</exception>
        public OrganizationHeaderViewModel(IOrganizationContextViewModel context)
        {
            ArgumentNullException.ThrowIfNull(context);

            this.presentation = context
                .WhenAnyValue(model => model.IsLoading, model => model.Location, model => model.Account, model => model.Organization,
                    model => model.Capabilities, model => model.IsInstallationAdministrator)
                .Select(_ => CreatePresentation(context))
                .ToProperty(this, viewModel => viewModel.Presentation, initialValue: OrganizationHeaderPresentation.Empty,
                    scheduler: ImmediateSequencer.Instance);

            this.Disposables.Add(this.presentation);
        }

        /// <summary>
        /// Gets what the header displays. It follows the organization context.
        /// </summary>
        public OrganizationHeaderPresentation Presentation => this.presentation.Value;

        /// <summary>
        /// Derives the presentation of the header from the properties of the organization context. Nothing is
        /// displayed while the context loads, once it failed, and while the properties of a new resolution are still
        /// being announced one by one, so a stale organization is never shown.
        /// </summary>
        /// <param name="context">The organization context.</param>
        /// <returns>The presentation of the header.</returns>
        private static OrganizationHeaderPresentation CreatePresentation(IOrganizationContextViewModel context)
        {
            var account = context.Account;

            if (context.IsLoading || account is null)
            {
                return OrganizationHeaderPresentation.Empty;
            }

            var location = context.Location;

            var accountPresentation = new OrganizationHeaderPresentation
            {
                Kind = location.Kind,
                Account = account,
                AccountItems = AccountItems,
                InstallationItems = context.IsInstallationAdministrator ? InstallationItems : []
            };

            return location.Kind switch
            {
                OrganizationLocationKind.Organization => CreateOrganizationPresentation(accountPresentation, location, context.Organization, context.Capabilities),
                OrganizationLocationKind.Installation => CreateInstallationPresentation(accountPresentation, location, context.IsInstallationAdministrator),
                _ => accountPresentation
            };
        }

        /// <summary>
        /// Builds the header of an organization page: the organization and its pages that the account may open.
        /// </summary>
        /// <param name="accountPresentation">The presentation with the account.</param>
        /// <param name="location">The location of the page.</param>
        /// <param name="organization">The designated organization, or <see langword="null" /> while there is none.</param>
        /// <param name="capabilities">What the current account may do in the organization, or <see langword="null" />.</param>
        /// <returns>The presentation of the header.</returns>
        private static OrganizationHeaderPresentation CreateOrganizationPresentation(OrganizationHeaderPresentation accountPresentation, OrganizationLocation location, Organization organization, OrganizationCapabilities capabilities)
        {
            if (organization is null || capabilities is null)
            {
                return OrganizationHeaderPresentation.Empty;
            }

            var scope = accountPresentation with
            {
                ScopeName = organization.Name,
                ScopePath = OrganizationRoutes.GetOrganizationPath(location.Slug, OrganizationSection.Overview),
                ScopeIcon = "building-2"
            };

            return WithSections(scope, Sections.First(descriptor => descriptor.Section == location.Section), Sections.Where(descriptor => capabilities.CanOpen(descriptor.Section)), section => OrganizationRoutes.GetOrganizationPath(location.Slug, section));
        }

        /// <summary>
        /// Builds the header of an installation administration page, for an Installation Administrator only: whatever the
        /// order in which the context announces its properties, an account without the role gets an empty header.
        /// </summary>
        /// <param name="accountPresentation">The presentation with the account.</param>
        /// <param name="location">The location of the page.</param>
        /// <param name="isInstallationAdministrator">A value indicating whether the account holds the Installation Administrator role.</param>
        /// <returns>The presentation of the header.</returns>
        private static OrganizationHeaderPresentation CreateInstallationPresentation(OrganizationHeaderPresentation accountPresentation, OrganizationLocation location, bool isInstallationAdministrator)
        {
            if (!isInstallationAdministrator)
            {
                return OrganizationHeaderPresentation.Empty;
            }

            var scope = accountPresentation with
            {
                ScopeName = "Installation",
                ScopePath = OrganizationRoutes.GetInstallationPath(InstallationSection.Organizations),
                ScopeIcon = "shield"
            };

            return WithSections(scope, InstallationSections.First(descriptor => descriptor.Section == location.InstallationSection), InstallationSections, OrganizationRoutes.GetInstallationPath);
        }

        /// <summary>
        /// Adds the page menu to a presentation: the label and icon of the current page, and an entry for each page.
        /// </summary>
        /// <typeparam name="TSection">The type of the pages.</typeparam>
        /// <param name="presentation">The presentation to complete.</param>
        /// <param name="current">The current page.</param>
        /// <param name="sections">The pages to offer, in the order of the menu.</param>
        /// <param name="getPath">Gives the route of a page.</param>
        /// <returns>The presentation with its page menu.</returns>
        private static OrganizationHeaderPresentation WithSections<TSection>(OrganizationHeaderPresentation presentation, SectionDescriptor<TSection> current, IEnumerable<SectionDescriptor<TSection>> sections, Func<TSection, string> getPath)
        {
            return presentation with
            {
                SectionLabel = current.Label,
                SectionIcon = current.Icon,
                SectionItems = [.. sections.Select(descriptor => new ActionMenuItem { Id = getPath(descriptor.Section), Label = descriptor.Label, Icon = descriptor.Icon, IsSelected = descriptor == current })]
            };
        }

        /// <summary>
        /// Describes how a page of an organization or of the installation administration appears in the header.
        /// </summary>
        /// <typeparam name="TSection">The type of the pages.</typeparam>
        /// <param name="Section">The page.</param>
        /// <param name="Label">The label of the page.</param>
        /// <param name="Icon">The name of the icon of the page.</param>
        private sealed record SectionDescriptor<TSection>(TSection Section, string Label, string Icon);
    }
}
