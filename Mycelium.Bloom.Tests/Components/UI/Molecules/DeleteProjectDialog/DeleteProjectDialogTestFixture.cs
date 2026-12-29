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
    using System.Linq;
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

        private int retried;

        [SetUp]
        public void SetUp()
        {
            this.retried = 0;
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Thermal Reference Models", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.viewModel = new Mock<IDeleteProjectDialogViewModel>();
            this.viewModel.SetupGet(model => model.IsOpen).Returns(true);
            this.viewModel.SetupGet(model => model.CanClose).Returns(true);
            this.viewModel.SetupGet(model => model.CanRetry).Returns(true);
            this.viewModel.SetupGet(model => model.TypedName).Returns(string.Empty);
            this.viewModel.SetupGet(model => model.Subject).Returns(new ProjectRowViewModel(project, new ProjectAccess(project.Id, true, true), DateTimeOffset.UtcNow, "orbital-systems"));
            this.viewModel.SetupGet(model => model.RetryCommand).Returns(ReactiveCommand.Create(() => { this.retried++; }));
        }

        [TearDown]
        public async Task TearDown()
        {
            this.portalHost.Dispose();
            await this.context.DisposeAsync();
        }

        [TestCase(true, false, false, false, 1, 0, false)]
        [TestCase(false, true, false, false, 0, 1, true)]
        [TestCase(false, true, true, false, 0, 1, false)]
        [TestCase(false, false, false, true, 0, 1, false)]
        public async Task VerifyTheDialogShowsTheImpactTheNameFieldOrTheRetry(bool isLoading, bool isUsed, bool isBlocked, bool failed, int skeletons, int alerts, bool asksForTheName)
        {
            this.viewModel.SetupGet(model => model.IsLoadingImpact).Returns(isLoading);
            this.viewModel.SetupGet(model => model.ImpactLoadFailed).Returns(failed);
            this.viewModel.SetupGet(model => model.DialogError).Returns(failed ? Error.Unexpected(ErrorCodes.Unavailable, "Failed.") : null);
            this.viewModel.SetupGet(model => model.Impact).Returns(failed || isLoading ? null : new ProjectDeletionImpact(2, 8, 4, isUsed ? ["Aurora Orbiter"] : [], ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, isBlocked));

            this.context.Render<DeleteProjectDialog>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            await this.portalHost.WaitForElementAsync("[role='dialog']");
            var nameFields = this.portalHost.FindComponents<BbInputGroupInput>();

            if (nameFields.Count > 0)
            {
                await this.portalHost.InvokeAsync(() => nameFields[0].Instance.JsOnInput("Thermal Reference Models"));
            }

            if (this.portalHost.FindAll("button").FirstOrDefault(button => button.TextContent.Trim() == "Try again") is { } retry)
            {
                await retry.ClickAsync();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.portalHost.FindComponents<BbSkeleton>(), Has.Count.EqualTo(skeletons));
                Assert.That(this.portalHost.FindAll("[role='alert']"), Has.Count.EqualTo(alerts));
                Assert.That(nameFields, Has.Count.EqualTo(asksForTheName ? 1 : 0));
                Assert.That(this.retried, Is.EqualTo(failed ? 1 : 0));
                this.viewModel.VerifySet(model => model.TypedName = "Thermal Reference Models", asksForTheName ? Times.Once() : Times.Never());
            }
        }
    }
}
