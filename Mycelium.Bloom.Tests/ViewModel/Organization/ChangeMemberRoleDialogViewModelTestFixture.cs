// ------------------------------------------------------------------------------------------------
// <copyright file="ChangeMemberRoleDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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
    public sealed class ChangeMemberRoleDialogViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationMemberService> memberService;

        private MemberRowViewModel row;

        private DateTimeOffset now;

        private Mock<ILogger<ChangeMemberRoleDialogViewModel>> logger;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.memberService = new Mock<IOrganizationMemberService>(MockBehavior.Strict);
            this.logger = new Mock<ILogger<ChangeMemberRoleDialogViewModel>>();
            this.now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            var user = MemberTestData.CreateMember(this.organization, "Hanna Weber", OrganizationMembershipRole.Member, ActivationStatus.Active, this.now.UtcDateTime, null);
            this.row = new MemberRowViewModel(user, this.organization.Id, this.now, true);
        }

        [Test]
        public async Task VerifySavingIsEnabledOnlyForAnotherRoleAndGivesItThenCloses()
        {
            var promoted = new OrganizationMember { Id = Guid.NewGuid(), OwningOrganization = this.organization, User = this.row.User, Role = OrganizationMembershipRole.Administrator };
            this.memberService
                .Setup(service => service.ChangeRoleAsync(this.organization.Id, this.row.User.Id, OrganizationMembershipRole.Administrator, It.IsAny<CancellationToken>()))
                .ReturnsAsync(promoted);
            var published = new List<OrganizationMember>();

            using var viewModel = this.CreateViewModel();
            using var subscription = viewModel.RoleChanged.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var sameRole = (viewModel.IsOpen, viewModel.Role, viewModel.CanSave);
            viewModel.Role = OrganizationMembershipRole.Administrator;
            var otherRole = viewModel.CanSave;
            await viewModel.SaveCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sameRole, Is.EqualTo((true, OrganizationMembershipRole.Member, false)));
                Assert.That(otherRole, Is.True);
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { promoted }));
            }
        }

        [Test]
        public async Task VerifyAnOwnerStartsOnTheAdministratorRoleWithNothingToSave()
        {
            var owner = MemberTestData.CreateMember(this.organization, "Elena Rossi", OrganizationMembershipRole.Owner, ActivationStatus.Active, this.now.UtcDateTime, null);

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(new MemberRowViewModel(owner, this.organization.Id, this.now, true)).ToTask();
            var opened = (viewModel.Role, viewModel.CanSave);
            viewModel.Role = OrganizationMembershipRole.Member;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(opened, Is.EqualTo((OrganizationMembershipRole.Administrator, false)));
                Assert.That(viewModel.CanSave, Is.True);
            }
        }

        [TestCase(ErrorType.Conflict, true)]
        [TestCase(ErrorType.Forbidden, false)]
        public async Task VerifyARefusalKeepsTheDialogOpenWithItsMessageAndTheLastAdministratorRuleResetsTheRole(ErrorType type, bool resetsTheRole)
        {
            this.memberService
                .Setup(service => service.ChangeRoleAsync(this.organization.Id, this.row.User.Id, OrganizationMembershipRole.Administrator, It.IsAny<CancellationToken>()))
                .ReturnsAsync(type == ErrorType.Conflict ? Error.Conflict(ErrorCodes.Conflict, "Refused.") : Error.Forbidden(ErrorCodes.Forbidden, "Refused."));

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            viewModel.Role = OrganizationMembershipRole.Administrator;
            await viewModel.SaveCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.DialogError?.Description, Is.EqualTo("Refused."));
                Assert.That(viewModel.Role, Is.EqualTo(resetsTheRole ? OrganizationMembershipRole.Member : OrganizationMembershipRole.Administrator));
            }
        }

        [Test]
        public async Task VerifyAFailedRequestShowsTheFailure()
        {
            this.memberService
                .Setup(service => service.ChangeRoleAsync(this.organization.Id, this.row.User.Id, OrganizationMembershipRole.Administrator, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("Down."));

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            viewModel.Role = OrganizationMembershipRole.Administrator;
            await viewModel.SaveCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Errors, Has.Count.EqualTo(1));
            }
        }

        private ChangeMemberRoleDialogViewModel CreateViewModel()
        {
            return new ChangeMemberRoleDialogViewModel(this.context.Object, this.memberService.Object, this.logger.Object);
        }
    }
}
