// ------------------------------------------------------------------------------------------------
// <copyright file="ProductFooterTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.ProductFooter
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.ProductFooter;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Common;

    [TestFixture]
    public sealed class ProductFooterTestFixture
    {
        private static readonly string[] ExpectedLinks = ["https://docs.example.org/bloom", "https://support.example.org/"];

        private BunitContext context;

        private Mock<IProductFooterViewModel> viewModel;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.viewModel = new Mock<IProductFooterViewModel>();
            this.viewModel.SetupGet(model => model.DocumentationUri).Returns(new Uri("https://docs.example.org/bloom"));
            this.viewModel.SetupGet(model => model.SupportUri).Returns(new Uri("https://support.example.org/"));
            this.viewModel.SetupGet(model => model.Version).Returns("v0.1.1");
            this.context.Services.AddSingleton(this.viewModel.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [Test]
        public void VerifyTheLinksOpenTheConfiguredAddressesInANewTabNextToTheVersion()
        {
            var footer = this.context.Render<ProductFooter>();
            var links = footer.FindAll("a");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(links.Select(link => link.GetAttribute("href")), Is.EqualTo(ExpectedLinks));
                Assert.That(links.Select(link => link.GetAttribute("target")), Is.All.EqualTo("_blank"));
                Assert.That(footer.Find("footer").TextContent, Does.Contain("v0.1.1"));
            }
        }
    }
}
