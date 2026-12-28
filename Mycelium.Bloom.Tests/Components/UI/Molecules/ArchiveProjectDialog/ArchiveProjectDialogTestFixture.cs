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

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.ArchiveProjectDialog;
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

        private int submitted;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora Orbiter", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.submitted = 0;
            this.viewModel = new Mock<IArchiveProjectDialogViewModel>();
            this.viewModel.SetupGet(model => model.IsOpen).Returns(true);
            this.viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            this.viewModel.SetupGet(model => model.CanClose).Returns(true);
            this.viewModel.SetupGet(model => model.Subject).Returns(new ProjectRowViewModel(project, new ProjectAccess(project.Id, true, true), DateTimeOffset.UtcNow, "orbital-systems"));
            this.viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { this.submitted++; }));
        }

        [TearDown]
        public async Task TearDown()
        {
            this.portalHost.Dispose();
            await this.context.DisposeAsync();
        }

        [Test]
        public async Task VerifyConfirmingArchivesTheProject()
        {
            this.context.Render<ArchiveProjectDialog>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            var buttons = await this.portalHost.WaitForElementsAsync("[role='dialog'] button", 2);
            await buttons.Single(button => button.TextContent.Trim() == "Archive").ClickAsync();

            Assert.That(this.submitted, Is.EqualTo(1));
        }
    }
}
