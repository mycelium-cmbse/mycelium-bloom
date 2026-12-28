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
    using Bunit.TestDoubles;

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
        private static readonly (string, bool)[] HomeLoad = [("/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/account", true)];

        private static readonly (string, bool)[] NoLoad = [];

        private BunitContext context;

        private Mock<IConnectViewModel> viewModel;

        private int connectCount;

        private bool accepts;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.connectCount = 0;
            this.accepts = false;
            this.viewModel = new Mock<IConnectViewModel>();
            this.viewModel.SetupProperty(model => model.ServerAddress, "https://fabric.example.org");
            this.viewModel.SetupGet(model => model.AddressErrors).Returns([]);
            this.viewModel.SetupGet(model => model.ServerErrors).Returns([]);
            this.viewModel.SetupGet(model => model.CanConnect).Returns(true);
            this.viewModel.SetupGet(model => model.ServerBasePath).Returns("/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/");
            this.viewModel.SetupGet(model => model.Connect).Returns(ReactiveCommand.Create(() => { this.connectCount++; return this.accepts; }));
            this.context.Services.AddSingleton<Func<IConnectViewModel>>(() => this.viewModel.Object);
            ProductFooterTestSetup.Configure(this.context.Services);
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

        [TestCase(true, false, true)]
        [TestCase(false, true, true)]
        [TestCase(false, false, false)]
        public async Task VerifyAnAcceptedAddressLoadsTheHomePageOfItsServerAndThePageReleasesItsViewModel(bool connectedAtStart, bool accepts, bool loadsHome)
        {
            this.viewModel.SetupGet(model => model.IsConnected).Returns(connectedAtStart);
            this.accepts = accepts;

            var page = this.context.Render<ServerConnection>();

            if (!connectedAtStart)
            {
                await page.Find("form").SubmitAsync();
            }

            var loads = this.context.Services.GetRequiredService<BunitNavigationManager>().History.Select(entry => (entry.Uri, entry.Options.ForceLoad)).ToArray();
            await this.context.DisposeComponentsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loads, Is.EqualTo(loadsHome ? HomeLoad : NoLoad));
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
