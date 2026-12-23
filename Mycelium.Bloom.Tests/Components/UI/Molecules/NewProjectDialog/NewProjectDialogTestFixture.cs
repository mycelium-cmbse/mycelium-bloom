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
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.NewProjectDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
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

        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        public void VerifyButtonsAndMessagesFollowTheState(bool canCreate, bool hasNameError, bool hasDialogError)
        {
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var created = 0;
            var viewModel = new Mock<INewProjectDialogViewModel>();
            viewModel.SetupProperty(model => model.IsOpen, true);
            viewModel.SetupGet(model => model.OrganizationName).Returns("Orbital Systems");
            viewModel.SetupGet(model => model.Name).Returns("Aurora Orbiter");
            viewModel.SetupGet(model => model.Description).Returns(string.Empty);
            viewModel.SetupGet(model => model.Mode).Returns(ProjectMode.Regular);
            viewModel.SetupGet(model => model.IsBranchingEnabled).Returns(true);
            viewModel.SetupGet(model => model.IsBranchingDefault).Returns(true);
            viewModel.SetupGet(model => model.DefaultBranch).Returns("main");
            viewModel.SetupGet(model => model.NameError).Returns(hasNameError ? Error.Conflict(ErrorCodes.Conflict, "Taken.") : null);
            viewModel.SetupGet(model => model.DialogError).Returns(hasDialogError ? Error.Unexpected(ErrorCodes.Unavailable, "Failed.") : null);
            viewModel.SetupGet(model => model.CanCreate).Returns(canCreate);
            viewModel.SetupGet(model => model.CreateCommand).Returns(ReactiveCommand.Create(() => { created++; }));

            this.context.Render<NewProjectDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var buttons = portalHost.WaitForElement("[role='dialog']").QuerySelectorAll("button");
            var create = buttons.Single(button => button.TextContent.Contains("Create project", StringComparison.Ordinal));
            var createEnabled = !create.HasAttribute("disabled");
            var nameErrors = portalHost.FindAll("#new-project-name-error").Count;
            var alerts = portalHost.FindAll("[role=alert]").Count;
            if (createEnabled)
            {
                create.Click();
            }
            else
            {
                buttons.Single(button => button.TextContent.Trim() == "Cancel").Click();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createEnabled, Is.EqualTo(canCreate));
                Assert.That(created, Is.EqualTo(canCreate ? 1 : 0));
                Assert.That(viewModel.Object.IsOpen, Is.EqualTo(canCreate));
                Assert.That(nameErrors, Is.EqualTo(hasNameError ? 1 : 0));
                Assert.That(alerts, Is.EqualTo(hasDialogError ? 1 : 0));
            }
        }
    }
}
