// ------------------------------------------------------------------------------------------------
// <copyright file="MemberDialogsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;
    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.CreateAccountDialog;
    using Mycelium.Bloom.Components.UI.Molecules.DeleteAccountDialog;
    using Mycelium.Bloom.Components.UI.Molecules.EditAccountDialog;
    using Mycelium.Bloom.Components.UI.Molecules.MemberAccessDialog;
    using Mycelium.Bloom.Components.UI.Molecules.RemoveMemberDialog;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class MemberDialogsTestFixture
    {
        private static readonly bool[] OnlyTheEmailIsReadOnly = [false, true];

        private BunitContext context;

        private IRenderedComponent<BbPortalHost> portalHost;

        private int submitted;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            this.submitted = 0;
        }

        [TearDown]
        public async Task TearDown()
        {
            this.portalHost.Dispose();
            await this.context.DisposeAsync();
        }

        [TestCase(ActivationStatus.Active, "Deactivate")]
        [TestCase(ActivationStatus.Suspended, "Reactivate")]
        public async Task VerifyTheAccessDialogNamesTheChangeAndMakesIt(ActivationStatus status, string verb)
        {
            var viewModel = this.CreateMemberDialog<IMemberAccessDialogViewModel, User>(status);
            viewModel.SetupGet(model => model.IsReactivation).Returns(status == ActivationStatus.Suspended);

            this.context.Render<MemberAccessDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var dialogText = await this.SubmitAsync(verb);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dialogText, Does.Contain($"{verb} Hanna Weber?"));
                Assert.That(dialogText, Does.Contain("Hanna.Weber@example.org · Member"));
                Assert.That(this.submitted, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyTheRemoveDialogRemovesTheMember()
        {
            var viewModel = this.CreateMemberDialog<IRemoveMemberDialogViewModel, Guid>(ActivationStatus.Active);

            this.context.Render<RemoveMemberDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var dialogText = await this.SubmitAsync("Remove member");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dialogText, Does.Contain("Remove Hanna Weber from Orbital Systems?"));
                Assert.That(this.submitted, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyTheDeleteDialogBindsTheTypedEmailAndDeletesTheAccount()
        {
            var viewModel = this.CreateMemberDialog<IDeleteAccountDialogViewModel, Guid>(ActivationStatus.Active);

            this.context.Render<DeleteAccountDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            await this.TypeAsync(0, "Hanna.Weber@example.org");
            await this.SubmitAsync("Delete account");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.submitted, Is.EqualTo(1));
                viewModel.VerifySet(model => model.TypedEmail = "Hanna.Weber@example.org", Times.Once());
            }
        }

        [Test]
        public async Task VerifyTheEditDialogBindsTheNameAndShowsTheEmailReadOnly()
        {
            var viewModel = this.CreateMemberDialog<IEditAccountDialogViewModel, User>(ActivationStatus.Active);

            this.context.Render<EditAccountDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            await this.TypeAsync(0, "Hanna Schmidt");
            var readOnlyFields = this.portalHost.FindAll("input").Select(input => input.HasAttribute("readonly")).ToList();
            await this.SubmitAsync("Save changes");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(readOnlyFields, Is.EqualTo(OnlyTheEmailIsReadOnly));
                Assert.That(this.submitted, Is.EqualTo(1));
                viewModel.VerifySet(model => model.Name = "Hanna Schmidt", Times.Once());
            }
        }

        [Test]
        public async Task VerifyTheCreateDialogBindsTheNameAndTheEmailAndCreatesTheAccount()
        {
            var viewModel = this.CreateDialog<ICreateAccountDialogViewModel>();

            this.context.Render<CreateAccountDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            await this.TypeAsync(0, "Marie Laurent");
            await this.TypeAsync(1, "m.laurent@example.org");
            await this.SubmitAsync("Create account");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.submitted, Is.EqualTo(1));
                viewModel.VerifySet(model => model.Name = "Marie Laurent", Times.Once());
                viewModel.VerifySet(model => model.Email = "m.laurent@example.org", Times.Once());
            }
        }

        private Mock<TDialog> CreateDialog<TDialog>()
            where TDialog : class, IFormDialogViewModel
        {
            var viewModel = new Mock<TDialog>();
            viewModel.SetupGet(model => model.IsOpen).Returns(true);
            viewModel.SetupGet(model => model.CanClose).Returns(true);
            viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { this.submitted++; }));

            return viewModel;
        }

        private Mock<TDialog> CreateMemberDialog<TDialog, TResult>(ActivationStatus status)
            where TDialog : class, IMemberDialogViewModel<TResult>
        {
            var organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            var user = MemberTestData.CreateMember(organization, "Hanna Weber", OrganizationMembershipRole.Member, status, DateTime.UnixEpoch, null);
            var row = new MemberRowViewModel(user, organization.Id, DateTimeOffset.UnixEpoch, new MemberRights(CanManageMembers: true));
            var viewModel = this.CreateDialog<TDialog>();
            viewModel.SetupGet(model => model.Subject).Returns(row);
            viewModel.SetupGet(model => model.OrganizationName).Returns(organization.Name);

            return viewModel;
        }

        private async Task TypeAsync(int field, string text)
        {
            await this.portalHost.WaitForElementAsync("[role='dialog']");
            await this.portalHost.InvokeAsync(() => this.portalHost.FindComponents<BbInputGroupInput>()[field].Instance.JsOnInput(text));
        }

        private async Task<string> SubmitAsync(string buttonText)
        {
            var dialog = await this.portalHost.WaitForElementAsync("[role='dialog']");
            var text = dialog.TextContent;
            await dialog.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == buttonText).ClickAsync();

            return text;
        }
    }
}
