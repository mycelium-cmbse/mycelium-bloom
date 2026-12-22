// ------------------------------------------------------------------------------------------------
// <copyright file="ArchiveProjectDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.ArchiveProjectDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.ArchiveProjectDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    [TestFixture]
    public sealed class ArchiveProjectDialogTestFixture
    {
        private BunitContext context;

        private IRenderedComponent<BbPortalHost> portalHost;

        private Mock<IArchiveProjectDialogViewModel> viewModel;

        private int confirmed;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora Orbiter", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.confirmed = 0;
            this.viewModel = new Mock<IArchiveProjectDialogViewModel>();
            this.viewModel.SetupProperty(model => model.IsOpen, true);
            this.viewModel.SetupGet(model => model.Project).Returns(new ProjectRowViewModel(project, new ProjectAccess(project.Id, true, true), DateTimeOffset.UtcNow, "orbital-systems"));
            this.viewModel.SetupGet(model => model.ConfirmCommand).Returns(ReactiveCommand.Create(() => { this.confirmed++; }));
        }

        [TearDown]
        public async Task TearDown()
        {
            this.portalHost.Dispose();
            await this.context.DisposeAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyTheDialogNamesTheProjectShowsTheRefusalAndConfirms(bool hasErrors)
        {
            this.viewModel.SetupGet(model => model.Errors).Returns(hasErrors ? [Error.Forbidden(ErrorCodes.Forbidden, "Refused.")] : []);

            this.context.Render<ArchiveProjectDialog>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            var dialog = await this.portalHost.WaitForElementAsync("[role='alertdialog']");
            var buttons = await this.portalHost.WaitForElementsAsync("[role='alertdialog'] button", 2);
            await buttons.Single(button => button.TextContent.Trim() == "Archive").ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dialog.TextContent, Does.Contain("Archive Aurora Orbiter?"));
                Assert.That(this.portalHost.FindAll("[role='alert']"), Has.Count.EqualTo(hasErrors ? 1 : 0));
                Assert.That(this.confirmed, Is.EqualTo(1));
            }
        }
    }
}
