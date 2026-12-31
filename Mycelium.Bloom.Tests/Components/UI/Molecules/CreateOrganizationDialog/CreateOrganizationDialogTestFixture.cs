// ------------------------------------------------------------------------------------------------
// <copyright file="CreateOrganizationDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.CreateOrganizationDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.CreateOrganizationDialog;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;

    using ReactiveUI;

    [TestFixture]
    public sealed class CreateOrganizationDialogTestFixture
    {
        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [Test]
        public async Task VerifyTheFieldsAreBoundTheSlugErrorShownAndTheOrganizationSent()
        {
            using var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var sent = 0;
            var viewModel = new Mock<ICreateOrganizationDialogViewModel>();
            viewModel.SetupGet(model => model.IsOpen).Returns(true);
            viewModel.SetupGet(model => model.CanClose).Returns(true);
            viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            viewModel.SetupGet(model => model.Name).Returns("Orbital Systems");
            viewModel.SetupGet(model => model.Slug).Returns("orbital-systems");
            viewModel.SetupGet(model => model.Description).Returns(string.Empty);
            viewModel.SetupGet(model => model.SlugError).Returns(OrganizationErrors.SlugTaken);
            viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { sent++; }));

            this.context.Render<CreateOrganizationDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            portalHost.WaitForElement("[role='dialog']");
            await portalHost.InvokeAsync(() => portalHost.FindComponents<BbInputGroupInput>()[0].Instance.JsOnInput("Deep Space Lab"));
            await portalHost.InvokeAsync(() => portalHost.FindComponents<BbInputGroupInput>()[1].Instance.JsOnInput("dsl"));
            await portalHost.InvokeAsync(() => portalHost.FindComponent<BbTextarea>().Instance.JsOnInput("Mission studies"));
            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Create organization", StringComparison.Ordinal)).ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(portalHost.FindComponents<BbFieldError>(), Has.Count.EqualTo(1));
                Assert.That(sent, Is.EqualTo(1));
                viewModel.VerifySet(model => model.Name = "Deep Space Lab", Times.Once());
                viewModel.VerifySet(model => model.Slug = "dsl", Times.Once());
                viewModel.VerifySet(model => model.Description = "Mission studies", Times.Once());
            }
        }
    }
}
