// ------------------------------------------------------------------------------------------------
// <copyright file="AccountDashboardTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.Pages.Organization
{
    using System;
    using System.Collections.ObjectModel;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using ErrorOr;

    using Microsoft.AspNetCore.Components;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.Pages.Organization;
    using Mycelium.Bloom.Components.UI.Organisms.AccountOrganizationsList;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Home;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;

    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class AccountDashboardTestFixture
    {
        private BunitContext context;

        private Mock<IHomeViewModel> viewModel;

        private Mock<IAccountOrganizationsViewModel> organizations;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.viewModel = new Mock<IHomeViewModel>();
            this.viewModel.SetupGet(model => model.IsConnected).Returns(true);
            this.viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<HomeProjectRowViewModel>([]));
            this.viewModel.SetupGet(model => model.Errors).Returns([]);
            this.context.Services.AddSingleton<Func<IHomeViewModel>>(() => this.viewModel.Object);
            var card = new OrganizationCardViewModel(new AccountOrganization(new Mycelium.SDK.POCO.Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" }, "orbital-systems", OrganizationMembershipRole.Member));
            this.organizations = new Mock<IAccountOrganizationsViewModel>();
            this.organizations.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<OrganizationCardViewModel>([card]));
            this.organizations.SetupGet(model => model.Errors).Returns([]);
            this.organizations.SetupGet(model => model.CreateOrganization).Returns(Mock.Of<ICreateOrganizationDialogViewModel>());
            this.context.Services.AddSingleton<Func<IAccountOrganizationsViewModel>>(() => this.organizations.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(0, false, false)]
        [TestCase(2, false, false)]
        [TestCase(2, true, false)]
        [TestCase(2, false, true)]
        public void VerifyThePageShowsTheProjectsTheLoadingTheFailureOrAnEmptyState(int projectCount, bool isBusy, bool hasFailed)
        {
            var rows = new ObservableCollection<HomeProjectRowViewModel>();

            for (var index = 0; index < projectCount; index++)
            {
                rows.Add(new HomeProjectRowViewModel(new Project { Id = Guid.NewGuid(), Name = $"Project {index}", Description = "A model" }, DateTimeOffset.UnixEpoch));
            }

            this.viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<HomeProjectRowViewModel>(rows));
            this.viewModel.SetupGet(model => model.IsBusy).Returns(isBusy);
            this.viewModel.SetupGet(model => model.Errors).Returns(hasFailed ? [Error.Unexpected()] : []);

            var page = this.context.Render<AccountDashboard>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(page.FindAll("[role=alert]"), Has.Count.EqualTo(hasFailed ? 1 : 0));
                Assert.That(page.FindAll("[role=status]"), Has.Count.EqualTo(isBusy ? 1 : 0));
                Assert.That(page.FindComponents<BbEmpty>(), Has.Count.EqualTo(projectCount == 0 && !isBusy && !hasFailed ? 1 : 0));
                Assert.That(page.FindAll("tbody tr"), Has.Count.EqualTo(isBusy || hasFailed ? 0 : projectCount));
                Assert.That(page.FindAll("tbody a[href^='workspace/modeling?project=']"), Has.Count.EqualTo(isBusy || hasFailed ? 0 : 2 * projectCount));
            }
        }

        [TestCase(true, "http://localhost/account")]
        [TestCase(false, "http://localhost/")]
        public async Task VerifyThePageGoesBackToTheStartPageWithoutAConnectionAndReleasesItsViewModel(bool isConnected, string expectedUri)
        {
            var navigation = this.context.Services.GetRequiredService<NavigationManager>();
            navigation.NavigateTo("/account");
            this.viewModel.SetupGet(model => model.IsConnected).Returns(isConnected);

            var page = this.context.Render<AccountDashboard>();
            var uri = navigation.Uri;
            var lists = page.FindComponents<AccountOrganizationsList>().Count;
            await this.context.DisposeComponentsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(uri, Is.EqualTo(expectedUri));
                Assert.That(lists, Is.EqualTo(isConnected ? 1 : 0));
                this.viewModel.Verify(model => model.Dispose(), Times.Once);
                this.organizations.Verify(model => model.Dispose(), isConnected ? Times.Once() : Times.Never());
            }
        }
    }
}
