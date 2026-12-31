// ------------------------------------------------------------------------------------------------
// <copyright file="AccountOrganizationsListTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.AccountOrganizationsList
{
    using System;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Organisms.AccountOrganizationsList;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class AccountOrganizationsListTestFixture
    {
        private static readonly string[] SortedHrefs = ["organizations/acme", "organizations/orbital-systems", "organizations/zeta"];

        private BunitContext context;

        private Mock<ICreateOrganizationDialogViewModel> dialog;

        private Mock<IAccountOrganizationsViewModel> viewModel;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.dialog = new Mock<ICreateOrganizationDialogViewModel>();
            this.viewModel = new Mock<IAccountOrganizationsViewModel>();
            this.viewModel.SetupGet(model => model.CreateOrganization).Returns(this.dialog.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyCreateOrganizationOpensTheDialogOnceTheListIsLoaded(bool canCreate)
        {
            this.viewModel.SetupGet(model => model.CanCreateOrganization).Returns(canCreate);
            var opened = 0;
            this.dialog.SetupGet(model => model.OpenCommand).Returns(ReactiveCommand.Create(() => { opened++; }));
            this.viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<OrganizationCardViewModel>([]));
            this.viewModel.SetupGet(model => model.Errors).Returns([]);

            var list = this.context.Render<AccountOrganizationsList>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            await list.Find("button").ClickAsync();

            Assert.That(opened, Is.EqualTo(canCreate ? 1 : 0));
        }

        [TestCase(3, false, false)]
        [TestCase(0, false, false)]
        [TestCase(0, true, false)]
        [TestCase(0, false, true)]
        public void VerifyTheListShowsTheCardsTheLoadingTheFailureOrTheFirstRunState(int cardCount, bool isBusy, bool hasFailed)
        {
            var cards = new ObservableCollection<OrganizationCardViewModel>();

            if (cardCount > 0)
            {
                cards.Add(new OrganizationCardViewModel(new AccountOrganization(new Organization { Id = Guid.NewGuid(), Name = "Zeta" }, "zeta", OrganizationMembershipRole.Owner)));
                cards.Add(new OrganizationCardViewModel(new AccountOrganization(new Organization { Id = Guid.NewGuid(), Name = "acme" }, "acme", OrganizationMembershipRole.Member)));
                cards.Add(new OrganizationCardViewModel(new AccountOrganization(new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" }, "orbital-systems", OrganizationMembershipRole.Member)));
            }

            this.viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<OrganizationCardViewModel>(cards));
            this.viewModel.SetupGet(model => model.IsBusy).Returns(isBusy);
            this.viewModel.SetupGet(model => model.Errors).Returns(hasFailed ? [Error.Unexpected()] : []);

            var list = this.context.Render<AccountOrganizationsList>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(list.FindAll("[role=alert]"), Has.Count.EqualTo(hasFailed ? 1 : 0));
                Assert.That(list.FindAll("[role=status]"), Has.Count.EqualTo(isBusy && !hasFailed ? 1 : 0));
                Assert.That(list.FindComponents<BbEmpty>(), Has.Count.EqualTo(cardCount == 0 && !isBusy && !hasFailed ? 1 : 0));
                Assert.That(list.FindAll("a[href^='organizations/']").Select(card => card.GetAttribute("href")), Is.EqualTo(cardCount == 0 ? [] : SortedHrefs));
            }
        }
    }
}
