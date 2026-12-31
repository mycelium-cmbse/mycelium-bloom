// ------------------------------------------------------------------------------------------------
// <copyright file="ChangeMemberRoleDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.ChangeMemberRoleDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.ChangeMemberRoleDialog;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class ChangeMemberRoleDialogTestFixture
    {
        private BunitContext context;

        private IRenderedComponent<BbPortalHost> portalHost;

        private Mock<IChangeMemberRoleDialogViewModel> viewModel;

        private int saved;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            var user = MemberTestData.CreateMember(organization, "Hanna Weber", OrganizationMembershipRole.Member, ActivationStatus.Active, new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc), null);
            this.saved = 0;
            this.viewModel = new Mock<IChangeMemberRoleDialogViewModel>();
            this.viewModel.SetupGet(model => model.IsOpen).Returns(true);
            this.viewModel.SetupGet(model => model.CanClose).Returns(true);
            this.viewModel.SetupProperty(model => model.Role, OrganizationMembershipRole.Member);
            this.viewModel.SetupGet(model => model.OrganizationName).Returns("Orbital Systems");
            this.viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            this.viewModel.SetupGet(model => model.Subject).Returns(new MemberRowViewModel(user, organization.Id, new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero), new MemberRights(true)));
            this.viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { this.saved++; }));
        }

        [TearDown]
        public async Task TearDown()
        {
            this.portalHost.Dispose();
            await this.context.DisposeAsync();
        }

        [Test]
        public async Task VerifyTheDialogNamesTheMemberAndSavesTheRole()
        {
            this.context.Render<ChangeMemberRoleDialog>(parameters => parameters.Add(component => component.ViewModel, this.viewModel.Object));
            var dialog = await this.portalHost.WaitForElementAsync("[role='dialog']");
            var save = dialog.QuerySelectorAll("button").Single(button => button.TextContent.Contains("Save changes", StringComparison.Ordinal));
            await save.ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dialog.TextContent, Does.Contain("Change role · Hanna Weber"));
                Assert.That(this.saved, Is.EqualTo(1));
            }
        }
    }
}
