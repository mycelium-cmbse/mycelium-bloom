// ------------------------------------------------------------------------------------------------
// <copyright file="ServerConnectionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.Pages
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;


    using Microsoft.AspNetCore.Components;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.Pages;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Session;

    using ReactiveUI;


    [TestFixture]
    public sealed class ServerConnectionTestFixture
    {
        private BunitContext context;

        private Mock<IConnectViewModel> viewModel;

        private int connectCount;

        private bool connects;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.connectCount = 0;
            this.connects = false;
            this.viewModel = new Mock<IConnectViewModel>();
            this.viewModel.SetupProperty(model => model.ServerAddress, "https://fabric.example.org");
            this.viewModel.SetupGet(model => model.AddressErrors).Returns([]);
            this.viewModel.SetupGet(model => model.ServerErrors).Returns([]);
            this.viewModel.SetupGet(model => model.CanConnect).Returns(true);
            this.viewModel.SetupGet(model => model.ServerBasePath).Returns("/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/");
            this.viewModel.SetupGet(model => model.Connect).Returns(ReactiveCommand.Create(() => { this.connectCount++; return this.connects; }));
            this.context.Services.AddSingleton<Func<IConnectViewModel>>(() => this.viewModel.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        public async Task VerifyARefusedAddressStaysUnderTheFieldAndAServerFailureInTheAlert(int fieldErrorCount, int alertCount)
        {
            this.viewModel.SetupGet(model => model.AddressErrors).Returns([.. Enumerable.Repeat("Refused", fieldErrorCount)]);
            this.viewModel.SetupGet(model => model.ServerErrors).Returns([.. Enumerable.Repeat("Unreachable", alertCount)]);
            var page = this.context.Render<ServerConnection>();

            await page.Find("form").SubmitAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.connectCount, Is.EqualTo(1));
                Assert.That(page.FindComponent<BbFieldError>().Instance.Errors, Has.Exactly(fieldErrorCount).Items);
                Assert.That(this.context.JSInterop.Invocations.Count(invocation => invocation.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(fieldErrorCount));
                Assert.That(page.FindComponents<BbAlert>(), Has.Count.EqualTo(alertCount));
                Assert.That(page.FindComponent<BbField>().Instance.IsInvalid, Is.EqualTo(fieldErrorCount > 0));
            }
        }

        [TestCase("6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01", "", "http://localhost/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/workspace/modeling?project=6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01")]
        [TestCase("6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01", "&returnOrganization=orbital-systems", "http://localhost/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/workspace/modeling?project=6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01&organization=orbital-systems")]
        [TestCase("%2F%2Fexample.org", "", "http://localhost/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/account")]
        public void VerifyAnOpenConnectionReturnsOnlyToTheWorkspaceOfAProject(string returnProject, string returnOrganization, string expectedUri)
        {
            var navigation = this.context.Services.GetRequiredService<NavigationManager>();
            navigation.NavigateTo($"/?returnProject={returnProject}{returnOrganization}");
            this.viewModel.SetupGet(model => model.IsConnected).Returns(true);

            this.context.Render<ServerConnection>();

            Assert.That(navigation.Uri, Is.EqualTo(expectedUri));
        }

        [TestCase(true, false, "http://localhost/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/account")]
        [TestCase(false, true, "http://localhost/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/account")]
        [TestCase(false, false, "http://localhost/")]
        public async Task VerifyAnOpenConnectionLeavesForTheHomePageAndThePageReleasesItsViewModel(bool connectedAtStart, bool connects, string expectedUri)
        {
            this.viewModel.SetupGet(model => model.IsConnected).Returns(connectedAtStart);
            this.connects = connects;

            var page = this.context.Render<ServerConnection>();

            if (!connectedAtStart)
            {
                await page.Find("form").SubmitAsync();
            }

            var uri = this.context.Services.GetRequiredService<NavigationManager>().Uri;
            await this.context.DisposeComponentsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(uri, Is.EqualTo(expectedUri));
                this.viewModel.Verify(model => model.Dispose(), Times.Once);
            }
        }

        [TestCase("aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv", 1)]
        [TestCase("account", 0)]
        public void VerifyTheServerThatAPageCouldNotOpenIsShownAsUnreachable(string server, int expectedCount)
        {
            this.context.Services.GetRequiredService<NavigationManager>().NavigateTo($"/?server={server}");

            this.context.Render<ServerConnection>();

            this.viewModel.Verify(model => model.ShowUnreachable(new Uri("https://fabric.example.org/")), Times.Exactly(expectedCount));
        }
    }
}
