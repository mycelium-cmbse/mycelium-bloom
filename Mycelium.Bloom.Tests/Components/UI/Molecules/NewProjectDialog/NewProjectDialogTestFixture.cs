// ------------------------------------------------------------------------------------------------
// <copyright file="NewProjectDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.NewProjectDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.NewProjectDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;

    using ReactiveUI;

    [TestFixture]
    public sealed class NewProjectDialogTestFixture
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

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyTheNameIsBoundItsRefusalShownAtTheFieldAndTheProjectCreated(bool hasNameError)
        {
            using var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var created = 0;
            var viewModel = new Mock<INewProjectDialogViewModel>();
            viewModel.SetupGet(model => model.IsOpen).Returns(true);
            viewModel.SetupGet(model => model.CanClose).Returns(true);
            viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            viewModel.SetupGet(model => model.OrganizationName).Returns("Orbital Systems");
            viewModel.SetupGet(model => model.Name).Returns("Aurora Orbiter");
            viewModel.SetupGet(model => model.Description).Returns(string.Empty);
            viewModel.SetupGet(model => model.Mode).Returns(ProjectMode.Regular);
            viewModel.SetupGet(model => model.IsBranchingEnabled).Returns(true);
            viewModel.SetupGet(model => model.IsBranchingDefault).Returns(true);
            viewModel.SetupGet(model => model.DefaultBranch).Returns("main");
            viewModel.SetupGet(model => model.NameError).Returns(hasNameError ? Error.Conflict(ErrorCodes.Conflict, "Taken.") : null);
            viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { created++; }));

            this.context.Render<NewProjectDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            portalHost.WaitForElement("[role='dialog']");
            var nameField = portalHost.FindComponents<BbInputGroupInput>()[0];
            await portalHost.InvokeAsync(() => nameField.Instance.JsOnInput("Ganymede Probe"));
            var fieldErrors = portalHost.FindComponents<BbFieldError>().Count;
            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Create project", StringComparison.Ordinal)).ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(fieldErrors, Is.EqualTo(hasNameError ? 1 : 0));
                Assert.That(created, Is.EqualTo(1));
                viewModel.VerifySet(model => model.Name = "Ganymede Probe", Times.Once());
            }
        }
    }
}
