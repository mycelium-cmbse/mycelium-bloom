// ------------------------------------------------------------------------------------------------
// <copyright file="ServerSessionGateTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.Layout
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

    using Mycelium.Bloom.Components.Layout;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Session;

    using ReactiveUI;

    [TestFixture]
    public sealed class ServerSessionGateTestFixture
    {
        private const string FabricSegment = "aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv";

        private static readonly (string, bool)[] StartPageLoad = [($"/?server={FabricSegment}", true)];

        private BunitContext context;

        private Mock<IServerSessionGateViewModel> viewModel;

        private int openCount;

        private bool opens;

        private bool showsPages;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.openCount = 0;
            this.opens = false;
            this.showsPages = false;
            this.viewModel = new Mock<IServerSessionGateViewModel>();
            this.viewModel.SetupProperty(model => model.BaseSegment);
            this.viewModel.SetupGet(model => model.ShowsPages).Returns(() => this.showsPages);
            this.viewModel.SetupGet(model => model.ServerName).Returns("fabric.example.org");
            this.viewModel.SetupGet(model => model.Open).Returns(ReactiveCommand.Create(() => { this.openCount++; this.showsPages = this.opens; return this.opens; }));
            this.context.Services.AddSingleton<Func<IServerSessionGateViewModel>>(() => this.viewModel.Object);
            ProductFooterTestSetup.Configure(this.context.Services);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true, true, false, true, 0)]
        [TestCase(false, false, true, false, 0)]
        [TestCase(true, false, true, true, 1)]
        public async Task VerifyThePagesShowOnceTheServerOfTheAddressIsOpen(bool isInteractive, bool showsPagesAtStart, bool opens, bool showsPages, int expectedOpenCount)
        {
            this.showsPages = showsPagesAtStart;
            this.opens = opens;
            this.context.SetRendererInfo(new RendererInfo("Server", isInteractive));

            var gate = this.context.Render<ServerSessionGate>(parameters => parameters.Add(component => component.BaseSegment, FabricSegment).AddChildContent("<article>page</article>"));
            var pageCount = gate.FindAll("article").Count;
            var connectingCount = gate.FindComponents<BbSpinner>().Count;
            await this.context.DisposeComponentsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pageCount, Is.EqualTo(showsPages ? 1 : 0));
                Assert.That(connectingCount, Is.EqualTo(showsPages ? 0 : 1));
                Assert.That(this.openCount, Is.EqualTo(expectedOpenCount));
                Assert.That(this.viewModel.Object.BaseSegment, Is.EqualTo(FabricSegment));
                this.viewModel.Verify(model => model.Dispose(), Times.Once);
            }
        }

        [Test]
        public void VerifyAServerThatCannotBeOpenedLeadsToTheStartPageWithTheServer()
        {
            this.context.SetRendererInfo(new RendererInfo("Server", true));

            var gate = this.context.Render<ServerSessionGate>(parameters => parameters.Add(component => component.BaseSegment, FabricSegment).AddChildContent("<article>page</article>"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(gate.FindAll("article"), Is.Empty);
                Assert.That(gate.FindComponents<BbSpinner>(), Has.Count.EqualTo(1));
                Assert.That(this.context.Services.GetRequiredService<BunitNavigationManager>().History.Select(entry => (entry.Uri, entry.Options.ForceLoad)), Is.EqualTo(StartPageLoad));
            }
        }
    }
}
