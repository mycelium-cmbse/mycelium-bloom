// ------------------------------------------------------------------------------------------------
// <copyright file="MembersViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using System.Linq;
    using System.Reactive.Subjects;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Time.Testing;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;
    using RxVoid = ReactiveUI.Primitives.RxVoid;

    [TestFixture]
    public sealed class MembersViewModelTestFixture
    {
        private static readonly string[] CopiedEmails = ["Jean.Dupont@example.org"];

        private static readonly string[] RowEntries = ["Copy email", "Change role…, Copy email", "Change role…, Copy email", "Copy email"];

        private static readonly string[] ManagedRowEntries = ["Copy email, Edit account…", "Copy email, Edit account…, Deactivate, Remove from organization…, Delete account…", "Copy email, Edit account…, Reactivate, Remove from organization…, Delete account…", "Copy email"];

        private static readonly string[] CreatedThenRenamed = ["Marie Laurent", "Jean Dupont", "Hanna Schmidt"];

        private DateTimeOffset now;

        private Organization organization;

        private User administrator;

        private User member;

        private User collaborator;

        private Organization partner;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationMemberService> memberService;

        private Mock<IPendingInvitationsViewModel> invitations;

        private Mock<IChangeMemberRoleDialogViewModel> changeRole;

        private Subject<OrganizationMember> changed;

        private Mock<IMemberAccessDialogViewModel> access;

        private Mock<IRemoveMemberDialogViewModel> remove;

        private Mock<IDeleteAccountDialogViewModel> deleteAccount;

        private Mock<ICreateAccountDialogViewModel> createAccount;

        private Mock<IEditAccountDialogViewModel> editAccount;

        private Subject<User> updated;

        private Subject<User> edited;

        private Subject<User> created;

        private Subject<Guid> removed;

        private Subject<Guid> deleted;

        private ReactiveCommand<MemberRowViewModel, RxVoid> open;

        private FakeTimeProvider timeProvider;

        private Mock<ILogger<MembersViewModel>> logger;

        private SynchronizationContext testContext;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.partner = new Organization { Id = Guid.NewGuid(), Name = "Payload Lab" };
            this.administrator = MemberTestData.CreateMember(this.organization, "Jean Dupont", OrganizationMembershipRole.Administrator, ActivationStatus.Active, new DateTime(2024, 1, 15, 0, 0, 0, DateTimeKind.Utc), this.now.UtcDateTime.AddHours(-2));
            this.member = MemberTestData.CreateMember(this.organization, "Hanna Weber", OrganizationMembershipRole.Member, ActivationStatus.Suspended, new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc), this.now.UtcDateTime.AddDays(-30));
            this.collaborator = MemberTestData.CreateOutsideCollaborator(this.partner, "Priya Nair", new DateTime(2024, 11, 5, 0, 0, 0, DateTimeKind.Utc), null);
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, true, true, true, true, true));
            this.memberService = new Mock<IOrganizationMemberService>(MockBehavior.Strict);
            this.invitations = new Mock<IPendingInvitationsViewModel>();
            this.changed = new Subject<OrganizationMember>();
            this.changeRole = new Mock<IChangeMemberRoleDialogViewModel>();
            this.changeRole.SetupGet(model => model.Results).Returns(this.changed);
            this.updated = new Subject<User>();
            this.edited = new Subject<User>();
            this.deleted = new Subject<Guid>();
            this.created = new Subject<User>();
            this.removed = new Subject<Guid>();
            this.open = ReactiveCommand.Create<MemberRowViewModel>(_ => { });
            this.access = new Mock<IMemberAccessDialogViewModel>();
            this.access.SetupGet(model => model.Results).Returns(this.updated);
            this.access.SetupGet(model => model.OpenCommand).Returns(this.open);
            this.editAccount = new Mock<IEditAccountDialogViewModel>();
            this.editAccount.SetupGet(model => model.Results).Returns(this.edited);
            this.editAccount.SetupGet(model => model.OpenCommand).Returns(this.open);
            this.remove = new Mock<IRemoveMemberDialogViewModel>();
            this.remove.SetupGet(model => model.Results).Returns(this.removed);
            this.remove.SetupGet(model => model.OpenCommand).Returns(this.open);
            this.deleteAccount = new Mock<IDeleteAccountDialogViewModel>();
            this.deleteAccount.SetupGet(model => model.Results).Returns(this.deleted);
            this.deleteAccount.SetupGet(model => model.OpenCommand).Returns(this.open);
            this.createAccount = new Mock<ICreateAccountDialogViewModel>();
            this.createAccount.SetupGet(model => model.Results).Returns(this.created);
            this.timeProvider = new FakeTimeProvider(this.now);
            this.logger = new Mock<ILogger<MembersViewModel>>();
        }

        [TearDown]
        public void TearDown()
        {
            this.changed.Dispose();
            this.updated.Dispose();
            this.edited.Dispose();
            this.deleted.Dispose();
            this.created.Dispose();
            this.removed.Dispose();
            this.open.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [Test]
        public void VerifyPeopleAreLoadedInTheOrderTheServiceReturnsThem()
        {
            this.SetUpMembers([this.administrator, this.member, this.collaborator]);

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.Members.Count, Is.EqualTo(3));
                Assert.That(viewModel.Rows, Has.Count.EqualTo(3));
                Assert.That(viewModel.Rows[0].User, Is.SameAs(this.administrator));
                Assert.That(viewModel.Rows[0].Role, Is.EqualTo(OrganizationMembershipRole.Administrator));
                Assert.That(viewModel.Rows[0].JoinedText, Is.EqualTo("Jan 2024"));
                Assert.That(viewModel.Rows[0].LastActiveText, Is.EqualTo("2 hours ago"));
                Assert.That(viewModel.Rows[2].Role, Is.Null);
                Assert.That(viewModel.Rows[2].LastActiveText, Is.EqualTo("Never"));
            }
        }

        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(null, null)]
        public void VerifyTheCapabilitiesOfTheContextGateTheInviteAndTheCollaborators(bool? canInvite, bool? canViewCollaborators)
        {
            var capabilities = canInvite is null ? null : new OrganizationCapabilities(true, true, true, canInvite.Value, canViewCollaborators.Value);
            this.context.SetupGet(model => model.Capabilities).Returns(capabilities);
            this.SetUpMembers([this.administrator]);

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanInviteMembers, Is.EqualTo(canInvite ?? false));
                Assert.That(viewModel.CanViewOutsideCollaborators, Is.EqualTo(canViewCollaborators ?? false));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyOnlyAnAccountThatMayInviteGetsThePendingInvitationsAndTheyAreDisposedWithTheViewModel(bool canInvite)
        {
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, true, true, canInvite, true, true));
            this.SetUpMembers([this.administrator]);

            var viewModel = this.CreateViewModel();
            var invitations = viewModel.Invitations;
            viewModel.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(invitations, canInvite ? Is.SameAs(this.invitations.Object) : Is.Null);
                this.invitations.Verify(model => model.Dispose(), canInvite ? Times.Once() : Times.Never());
            }
        }

        [Test]
        public void VerifyTheRowMenuOffersChangeRoleOnlyToAdministratorsAndMembersAndARoleChangeReplacesTheRow()
        {
            var owner = MemberTestData.CreateMember(this.organization, "Elena Rossi", OrganizationMembershipRole.Owner, ActivationStatus.Active, new DateTime(2023, 6, 1, 0, 0, 0, DateTimeKind.Utc), null);
            this.SetUpMembers([owner, this.administrator, this.member, this.collaborator]);
            var promoted = new OrganizationMember { Id = Guid.NewGuid(), OwningOrganization = this.organization, User = this.member, Role = OrganizationMembershipRole.Administrator };
            using var openRoleDialog = ReactiveCommand.Create<MemberRowViewModel>(_ => { });
            this.changeRole.SetupGet(model => model.OpenCommand).Returns(openRoleDialog);

            using var viewModel = this.CreateViewModel();
            var entries = viewModel.Rows.Select(row => string.Join(", ", row.Actions.Select(action => action.Label))).ToList();
            this.changeRole.SetupGet(model => model.Subject).Returns(viewModel.Rows[2]);
            this.changed.OnNext(promoted);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(entries, Is.EqualTo(RowEntries));
                Assert.That(viewModel.Rows.Select(row => row.Role), Is.EqualTo(new OrganizationMembershipRole?[] { OrganizationMembershipRole.Owner, OrganizationMembershipRole.Administrator, OrganizationMembershipRole.Administrator, null }));
                Assert.That(viewModel.Rows[2].User, Is.SameAs(this.member));
            }
        }

        [Test]
        public async Task VerifyCopyEmailAsksTheViewToCopyTheEmailOfTheRow()
        {
            this.SetUpMembers([this.administrator]);
            var copied = new List<string>();

            using var viewModel = this.CreateViewModel();
            using var handler = viewModel.CopyEmail.RegisterHandler(interaction =>
            {
                copied.Add(interaction.Input);
                interaction.SetOutput(RxVoid.Default);
            });
            await viewModel.CopyEmailCommand.Execute(viewModel.Rows[0]).ToTask();

            Assert.That(copied, Is.EqualTo(CopiedEmails));
        }

        [Test]
        public void VerifyTheRowMenuOffersTheLifecycleOfTheOtherMembers()
        {
            this.SetUpManager();
            var current = this.context.Object.Account;
            this.SetUpMembers([current, this.administrator, this.member, this.collaborator]);

            using var viewModel = this.CreateViewModel();
            var entries = viewModel.Rows.Select(row => string.Join(", ", row.Actions.Select(action => action.Label))).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanManageMembers, Is.True);
                Assert.That(viewModel.ChangeRole, Is.Null);
                Assert.That(entries, Is.EqualTo(ManagedRowEntries));
            }
        }

        [Test]
        public void VerifyTheListFollowsTheResultsOfItsDialogs()
        {
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, CanChangeMemberRoles: true, CanManageMembers: true));
            this.changeRole.SetupGet(model => model.OpenCommand).Returns(this.open);
            this.SetUpMembers([this.administrator, this.member]);
            var renamed = new User { Id = this.member.Id, UserName = "Hanna Schmidt", Email = this.member.Email, Status = ActivationStatus.Active, IsPartOfOrganizations = this.member.IsPartOfOrganizations };

            using var viewModel = this.CreateViewModel();
            this.changeRole.SetupGet(model => model.Subject).Returns(viewModel.Rows[1]);
            this.changed.OnNext(new OrganizationMember { Id = Guid.NewGuid(), OwningOrganization = this.organization, User = this.member, Role = OrganizationMembershipRole.Administrator });
            this.created.OnNext(MemberTestData.CreateMember(this.organization, "Marie Laurent", OrganizationMembershipRole.Member, ActivationStatus.Pending, this.now.UtcDateTime, null));
            this.edited.OnNext(renamed);
            this.updated.OnNext(new User { Id = this.administrator.Id, UserName = this.administrator.UserName, Email = this.administrator.Email, Status = ActivationStatus.Suspended, IsPartOfOrganizations = this.administrator.IsPartOfOrganizations });
            var names = viewModel.Rows.Select(row => row.User.UserName).ToList();
            var updatedRow = viewModel.Rows[2];
            var suspendedRow = viewModel.Rows[1];
            this.removed.OnNext(this.member.Id);
            this.deleted.OnNext(this.administrator.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(names, Is.EqualTo(CreatedThenRenamed));
                Assert.That((updatedRow.Role, updatedRow.User.Status), Is.EqualTo((OrganizationMembershipRole.Administrator, ActivationStatus.Active)));
                Assert.That(suspendedRow.User.Status, Is.EqualTo(ActivationStatus.Suspended));
                Assert.That(viewModel.Rows, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyAMemberGoneElsewhereClosesTheConfirmationAndReloadsTheList()
        {
            this.SetUpManager();
            this.memberService.SetupSequence(service => service.GetMembersAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<User>>([this.administrator, this.member]))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<User>>([this.administrator]));
            this.memberService.Setup(service => service.RemoveMemberAsync(this.organization.Id, this.member.Id, It.IsAny<CancellationToken>())).ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "Gone."));
            var dialog = new RemoveMemberDialogViewModel(this.context.Object, this.memberService.Object, Mock.Of<ILogger<RemoveMemberDialogViewModel>>());

            using var viewModel = this.CreateViewModel(dialog);
            await viewModel.Remove.OpenCommand.Execute(viewModel.Rows[1]).ToTask();
            await viewModel.Remove.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.Remove.IsOpen, Is.False);
                Assert.That(viewModel.Rows, Has.Count.EqualTo(1));
                this.memberService.Verify(service => service.GetMembersAsync(this.organization.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        private void SetUpManager()
        {
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, CanManageMembers: true));
            this.context.SetupGet(model => model.Account).Returns(MemberTestData.CreateMember(this.organization, "Demo Account", OrganizationMembershipRole.Administrator, ActivationStatus.Active, this.now.UtcDateTime, null));
        }

        private void SetUpMembers(User[] members)
        {
            this.memberService.Setup(service => service.GetMembersAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<User>>(members));
        }

        private MembersViewModel CreateViewModel(IRemoveMemberDialogViewModel removeDialog = null)
        {
            return new MembersViewModel(this.context.Object, this.memberService.Object, () => this.invitations.Object, this.timeProvider, this.logger.Object, new MemberDialogFactories(() => this.changeRole.Object, () => this.access.Object, () => removeDialog ?? this.remove.Object, () => this.deleteAccount.Object, () => this.createAccount.Object, () => this.editAccount.Object));
        }
    }
}
