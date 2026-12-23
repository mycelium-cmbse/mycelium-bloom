// ------------------------------------------------------------------------------------------------
// <copyright file="DeleteProjectDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.DeleteProjectDialog
{
    using System;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;
    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.DeleteProjectDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    [TestFixture]
    public sealed class DeleteProjectDialogTestFixture
    {
        private BunitContext context;

        private IRenderedComponent<BbPortalHost> portalHost;

        private Mock<IDeleteProjectDialogViewModel> viewModel;

        private int confirmed;

        [SetUp]
        public void SetUp()
        {
            this.confirmed = 0;
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Thermal Reference Models", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.viewModel = new Mock<IDeleteProjectDialogViewModel>();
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

        [TestCase(true, false, false, 1, 0, false)]
        [TestCase(false, true, false, 0, 1, false)]
        [TestCase(false, false, true, 0, 1, true)]
        public async Task VerifyTheDialogShowsTheImpactTheUsingProjectsOrTheFailure(bool isLoading, bool isUsed, bool failed, int skeletons, int alerts, bool confirms)
        {
            this.viewModel.SetupGet(model => model.IsLoadingImpact).Returns(isLoading);
            this.viewModel.SetupGet(model => model.ImpactLoadFailed).Returns(failed);
            this.viewModel.SetupGet(model => model.CanConfirm).Returns(failed);
            this.viewModel.SetupGet(model => model.DialogError).Returns(failed ? Error.Unexpected(ErrorCodes.Unavailable, "Failed.") : null);
            this.viewModel.SetupGet(model => model.Impact).Returns(failed || isLoading ? null : new ProjectDeletionImpact(2, 8, 4, isUsed ? ["Aurora Orbiter"] : [], ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed));

            this.context.Render<DeleteProjectDialog>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            await this.portalHost.WaitForElementAsync("[role='alertdialog']");
            var confirm = this.portalHost.FindComponents<BbButton>()[^1];
            var enabled = !confirm.Instance.Disabled;

            if (enabled)
            {
                await confirm.Find("button").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.portalHost.FindComponents<BbSkeleton>(), Has.Count.EqualTo(skeletons));
                Assert.That(this.portalHost.FindAll("[role='alert']"), Has.Count.EqualTo(alerts));
                Assert.That(enabled, Is.EqualTo(confirms));
                Assert.That(this.confirmed, Is.EqualTo(confirms ? 1 : 0));
            }
        }
    }
}
