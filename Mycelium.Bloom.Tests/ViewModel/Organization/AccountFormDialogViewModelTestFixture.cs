// ------------------------------------------------------------------------------------------------
// <copyright file="AccountFormDialogViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Organization
{
    using System;
    using System.Collections.Generic;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class AccountFormDialogViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationMemberService> memberService;

        private MemberRowViewModel row;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.memberService = new Mock<IOrganizationMemberService>(MockBehavior.Strict);
            var user = MemberTestData.CreateMember(this.organization, "Hanna Weber", OrganizationMembershipRole.Member, ActivationStatus.Active, DateTime.UnixEpoch, null);
            this.row = new MemberRowViewModel(user, this.organization.Id, DateTimeOffset.UnixEpoch, new MemberRights(CanManageMembers: true));
        }

        [TestCase("Marie Laurent", "m.laurent@example.org", true, null, null)]
        [TestCase("Marie Laurent", "m.laurent", false, null, "Enter a valid email address.")]
        [TestCase(" ", " ", false, "Enter the full name.", "Enter an email address.")]
        [TestCase("", "", false, null, null)]
        public async Task VerifyTheNameAndTheEmailAreCheckedOnceTyped(string name, string email, bool expectedCanSubmit, string expectedNameError, string expectedEmailError)
        {
            using var viewModel = this.CreateCreateDialog();
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Name = name;
            viewModel.Email = email;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanSubmit, Is.EqualTo(expectedCanSubmit));
                Assert.That(viewModel.NameError?.Description, Is.EqualTo(expectedNameError));
                Assert.That(viewModel.EmailError?.Description, Is.EqualTo(expectedEmailError));
            }
        }

        [Test]
        public async Task VerifyATakenEmailIsShownOnItsFieldThenTheTrimmedAccountIsCreated()
        {
            var created = new User { Id = Guid.NewGuid(), UserName = "Marie Laurent" };
            this.memberService.SetupSequence(service => service.CreateAccountAsync(this.organization.Id, new CreateAccountRequest("Marie Laurent", "m.laurent@example.org"), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.Conflict(ErrorCodes.Conflict, "Taken.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Email }))
                .ReturnsAsync(created);
            var published = new List<User>();

            using var viewModel = this.CreateCreateDialog();
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Name = " Marie Laurent";
            viewModel.Email = "m.laurent@example.org ";
            await viewModel.SubmitCommand.Execute().ToTask();
            var refused = (viewModel.IsOpen, viewModel.EmailError?.Description, viewModel.DialogError);
            await viewModel.SubmitCommand.Execute().ToTask();
            var closed = !viewModel.IsOpen;
            await viewModel.OpenCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(refused, Is.EqualTo((true, "Taken.", (Error?)null)));
                Assert.That(closed, Is.True);
                Assert.That(published, Is.EqualTo(new[] { created }));
                Assert.That((viewModel.Name, viewModel.Email), Is.EqualTo((string.Empty, string.Empty)));
            }
        }

        [TestCase("Hanna Weber", false, null)]
        [TestCase(" Hanna Weber ", false, null)]
        [TestCase("", false, "Enter the full name.")]
        [TestCase("Hanna Schmidt", true, null)]
        public async Task VerifySavingNeedsAnotherNameThatIsNotEmpty(string name, bool expectedCanSubmit, string expectedNameError)
        {
            using var viewModel = this.CreateEditDialog();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var initialName = viewModel.Name;
            viewModel.Name = name;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(initialName, Is.EqualTo("Hanna Weber"));
                Assert.That(viewModel.CanSubmit, Is.EqualTo(expectedCanSubmit));
                Assert.That(viewModel.NameError?.Description, Is.EqualTo(expectedNameError));
            }
        }

        [Test]
        public async Task VerifyAnAccountThatMayNotBeEditedIsNeverRenamed()
        {
            var collaborator = new MemberRowViewModel(new User { Id = Guid.NewGuid(), UserName = "Mei Chen" }, this.organization.Id, DateTimeOffset.UnixEpoch, new MemberRights(CanManageMembers: true));
            this.memberService.Setup(service => service.UpdateAccountAsync(this.organization.Id, collaborator.User.Id, "Mei Lin", It.IsAny<CancellationToken>())).ReturnsAsync(collaborator.User);

            using var viewModel = this.CreateEditDialog();
            await viewModel.OpenCommand.Execute(collaborator).ToTask();
            viewModel.Name = "Mei Lin";
            await viewModel.SubmitCommand.Execute().ToTask();

            this.memberService.VerifyNoOtherCalls();
        }

        [Test]
        public async Task VerifyTheTrimmedNameIsSavedAndTheAccountPublished()
        {
            var renamed = new User { Id = this.row.User.Id, UserName = "Hanna Schmidt" };
            this.memberService.Setup(service => service.UpdateAccountAsync(this.organization.Id, this.row.User.Id, "Hanna Schmidt", It.IsAny<CancellationToken>())).ReturnsAsync(renamed);
            var published = new List<User>();

            using var viewModel = this.CreateEditDialog();
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            viewModel.Name = " Hanna Schmidt ";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { renamed }));
            }
        }

        private CreateAccountDialogViewModel CreateCreateDialog()
        {
            return new CreateAccountDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<CreateAccountDialogViewModel>>());
        }

        private EditAccountDialogViewModel CreateEditDialog()
        {
            return new EditAccountDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<EditAccountDialogViewModel>>());
        }
    }
}
