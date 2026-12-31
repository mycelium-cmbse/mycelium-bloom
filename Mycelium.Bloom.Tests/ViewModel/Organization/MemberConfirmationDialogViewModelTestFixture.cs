// ------------------------------------------------------------------------------------------------
// <copyright file="MemberConfirmationDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class MemberConfirmationDialogViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationMemberService> memberService;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.memberService = new Mock<IOrganizationMemberService>(MockBehavior.Strict);
        }

        [TestCase(ActivationStatus.Active, ActivationStatus.Suspended)]
        [TestCase(ActivationStatus.Suspended, ActivationStatus.Active)]
        [TestCase(ActivationStatus.Archived, ActivationStatus.Active)]
        public async Task VerifyTheStatusOfTheMemberDecidesWhetherTheyAreDeactivatedOrReactivated(ActivationStatus status, ActivationStatus expected)
        {
            var row = this.CreateRow(OrganizationMembershipRole.Member, status);
            this.memberService.Setup(service => service.DeactivateMemberAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = row.User.Id, Status = ActivationStatus.Suspended });
            this.memberService.Setup(service => service.ReactivateMemberAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = row.User.Id, Status = ActivationStatus.Active });
            var published = new List<ActivationStatus>();

            using var viewModel = new MemberAccessDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<MemberAccessDialogViewModel>>());
            using var subscription = viewModel.Results.Subscribe(user => published.Add(user.Status));
            await viewModel.OpenCommand.Execute(row).ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.OrganizationName, Is.EqualTo("Orbital Systems"));
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { expected }));
            }
        }

        [TestCase(OrganizationMembershipRole.Member, true)]
        [TestCase(OrganizationMembershipRole.Owner, false)]
        public async Task VerifyAMemberIsRemovedButNeverTheOwner(OrganizationMembershipRole role, bool expectedRemoved)
        {
            var row = this.CreateRow(role, ActivationStatus.Active);
            this.memberService.Setup(service => service.RemoveMemberAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(row.User.Id);
            var published = new List<Guid>();

            using var viewModel = new RemoveMemberDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<RemoveMemberDialogViewModel>>());
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(row).ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(published, expectedRemoved ? Is.EqualTo(new[] { row.User.Id }) : Is.Empty);
                Assert.That(viewModel.IsOpen, Is.EqualTo(!expectedRemoved));
            }
        }

        [Test]
        public async Task VerifyTheAccessAndTheAccountOfTheOwnerNeverChange()
        {
            var row = this.CreateRow(OrganizationMembershipRole.Owner, ActivationStatus.Active);
            this.memberService.Setup(service => service.DeactivateMemberAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(row.User);
            this.memberService.Setup(service => service.DeleteAccountAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(row.User.Id);

            using var access = new MemberAccessDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<MemberAccessDialogViewModel>>());
            using var delete = new DeleteAccountDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<DeleteAccountDialogViewModel>>());
            await access.OpenCommand.Execute(row).ToTask();
            await access.SubmitCommand.Execute().ToTask();
            await delete.OpenCommand.Execute(row).ToTask();
            delete.TypedEmail = row.User.Email;
            await delete.SubmitCommand.Execute().ToTask();

            this.memberService.VerifyNoOtherCalls();
        }

        [Test]
        public async Task VerifyAnAccountIsDeletedOnlyOnceItsEmailIsTypedAndTheNextOpeningStartsEmpty()
        {
            var row = this.CreateRow(OrganizationMembershipRole.Member, ActivationStatus.Active);
            this.memberService.Setup(service => service.DeleteAccountAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(row.User.Id);
            var published = new List<Guid>();

            using var viewModel = new DeleteAccountDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<DeleteAccountDialogViewModel>>());
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(row).ToTask();
            var untyped = viewModel.CanSubmit;
            viewModel.TypedEmail = "someone.else@example.org";
            var otherEmail = viewModel.CanSubmit;
            viewModel.TypedEmail = $" {row.User.Email.ToUpperInvariant()} ";
            await viewModel.SubmitCommand.Execute().ToTask();
            await viewModel.OpenCommand.Execute(row).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(untyped, Is.False);
                Assert.That(otherEmail, Is.False);
                Assert.That(published, Is.EqualTo(new[] { row.User.Id }));
                Assert.That(viewModel.TypedEmail, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyTheLastAdministratorRefusalKeepsTheDialogOpenWithItsMessage()
        {
            var row = this.CreateRow(OrganizationMembershipRole.Administrator, ActivationStatus.Active);
            this.memberService.Setup(service => service.DeactivateMemberAsync(this.organization.Id, row.User.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Error.Conflict(ErrorCodes.Conflict, "An organization must keep at least one Organization Administrator."));

            using var viewModel = new MemberAccessDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<MemberAccessDialogViewModel>>());
            await viewModel.OpenCommand.Execute(row).ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.DialogError?.Description, Is.EqualTo("An organization must keep at least one Organization Administrator."));
            }
        }

        private MemberRowViewModel CreateRow(OrganizationMembershipRole role, ActivationStatus status)
        {
            var user = MemberTestData.CreateMember(this.organization, "Hanna Weber", role, status, DateTime.UnixEpoch, null);

            return new MemberRowViewModel(user, this.organization.Id, DateTimeOffset.UnixEpoch, new MemberRights(CanManageMembers: true));
        }
    }
}
