// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationSettingsViewTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.OrganizationSettingsView
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Organisms.OrganizationPolicies;
    using Mycelium.Bloom.Components.UI.Organisms.OrganizationSettingsView;
    using Mycelium.Bloom.Components.UI.Organisms.ProjectDefaults;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;

    using ReactiveUI;

    [TestFixture]
    public sealed class OrganizationSettingsViewTestFixture
    {
        private static readonly Error Refusal = Error.Forbidden(ErrorCodes.Forbidden, "Refused.");

        private BunitContext context;

        private Mock<IOrganizationSettingsViewModel> viewModel;

        private Mock<IOrganizationPoliciesViewModel> policies;

        private Mock<IProjectDefaultsViewModel> projectDefaults;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.policies = new Mock<IOrganizationPoliciesViewModel>();
            this.policies.SetupGet(model => model.Errors).Returns([]);
            this.projectDefaults = new Mock<IProjectDefaultsViewModel>();
            this.projectDefaults.SetupGet(model => model.Errors).Returns([]);
            this.viewModel = new Mock<IOrganizationSettingsViewModel>();
            this.viewModel.SetupGet(model => model.Errors).Returns([]);
            this.viewModel.SetupGet(model => model.Policies).Returns(this.policies.Object);
            this.viewModel.SetupGet(model => model.ProjectDefaults).Returns(this.projectDefaults.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public async Task VerifyTheViewShowsTheReadItsErrorOrTheCards(bool isBusy, bool failed)
        {
            var retries = 0;
            this.viewModel.SetupGet(model => model.IsBusy).Returns(isBusy);
            this.viewModel.SetupGet(model => model.Errors).Returns(failed ? [Refusal] : []);
            this.viewModel.SetupGet(model => model.RetryCommand).Returns(ReactiveCommand.Create(() => { retries++; }));

            var component = this.context.Render<OrganizationSettingsView>(parameters => parameters.Add(view => view.ViewModel, this.viewModel.Object));

            if (failed)
            {
                await component.FindAll("button").Single(button => button.TextContent.Contains("Try again", StringComparison.Ordinal)).ClickAsync();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll("[role=status]"), Has.Count.EqualTo(isBusy ? 1 : 0));
                Assert.That(component.FindAll("[role=alert]"), Has.Count.EqualTo(failed ? 1 : 0));
                Assert.That(component.HasComponent<OrganizationPolicies>(), Is.EqualTo(!isBusy && !failed));
                Assert.That(component.HasComponent<ProjectDefaults>(), Is.EqualTo(!isBusy && !failed));
                Assert.That(retries, Is.EqualTo(failed ? 1 : 0));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyTheControlsWaitForTheRunningSave(bool isBusy)
        {
            this.policies.SetupGet(model => model.IsBusy).Returns(isBusy);
            this.projectDefaults.SetupGet(model => model.IsBusy).Returns(isBusy);
            this.projectDefaults.SetupGet(model => model.CanSave).Returns(!isBusy);
            this.projectDefaults.SetupGet(model => model.CanCancel).Returns(!isBusy);

            var component = this.context.Render<OrganizationSettingsView>(parameters => parameters.Add(view => view.ViewModel, this.viewModel.Object));
            var defaults = component.FindComponent<ProjectDefaults>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindComponent<OrganizationPolicies>().Find("[role=switch]").GetAttribute("aria-disabled") == "true", Is.EqualTo(isBusy));
                Assert.That(defaults.FindComponent<BbSwitch>().Instance.Disabled, Is.EqualTo(isBusy));
                Assert.That(defaults.FindComponent<BbSelect<ProjectDeletionPolicy>>().Instance.Disabled, Is.EqualTo(isBusy));
                Assert.That(defaults.FindComponents<BbButton>().Select(button => button.Instance.Disabled), Is.All.EqualTo(isBusy));
            }
        }

        [Test]
        public async Task VerifyTheCardsSendTheChangesAndShowTheirOwnErrors()
        {
            var membersCanCreateProjects = false;
            var saves = 0;
            var cancels = 0;
            this.policies.SetupGet(model => model.ChangeMembersCanCreateProjectsCommand).Returns(ReactiveCommand.Create<bool>(enabled => { membersCanCreateProjects = enabled; }));
            this.policies.SetupGet(model => model.Errors).Returns([Refusal]);
            this.projectDefaults.SetupGet(model => model.CanSave).Returns(true);
            this.projectDefaults.SetupGet(model => model.CanCancel).Returns(true);
            this.projectDefaults.SetupGet(model => model.SaveCommand).Returns(ReactiveCommand.Create(() => { saves++; }));
            this.projectDefaults.SetupGet(model => model.CancelCommand).Returns(ReactiveCommand.Create(() => { cancels++; }));

            var component = this.context.Render<OrganizationSettingsView>(parameters => parameters.Add(view => view.ViewModel, this.viewModel.Object));
            await component.InvokeAsync(() => component.FindComponent<OrganizationPolicies>().FindComponent<BbSwitch>().Instance.CheckedChanged.InvokeAsync(true));
            var defaults = component.FindComponent<ProjectDefaults>();
            await component.InvokeAsync(() => defaults.FindComponent<BbSwitch>().Instance.CheckedChanged.InvokeAsync(true));
            await component.InvokeAsync(() => defaults.FindComponent<BbSelect<ProjectDeletionPolicy>>().Instance.ValueChanged.InvokeAsync(ProjectDeletionPolicy.BlockedWhenAnyVersionUsed));
            await defaults.FindAll("button").Single(button => button.TextContent.Contains("Save changes", StringComparison.Ordinal)).ClickAsync();
            await defaults.FindAll("button").Single(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal)).ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(membersCanCreateProjects, Is.True);
                Assert.That(component.FindComponent<OrganizationPolicies>().FindAll("[role=alert]"), Has.Count.EqualTo(1));
                Assert.That(defaults.FindAll("[role=alert]"), Is.Empty);
                Assert.That(saves, Is.EqualTo(1));
                Assert.That(cancels, Is.EqualTo(1));
                this.projectDefaults.VerifySet(model => model.BranchingEnabled = true, Times.Once);
                this.projectDefaults.VerifySet(model => model.DeletionPolicy = ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, Times.Once);
            }
        }
    }
}
