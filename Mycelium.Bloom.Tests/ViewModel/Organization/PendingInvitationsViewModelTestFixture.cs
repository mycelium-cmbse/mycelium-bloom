// ------------------------------------------------------------------------------------------------
// <copyright file="PendingInvitationsViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Linq;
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
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class PendingInvitationsViewModelTestFixture
    {
        private static readonly string[] SentFirst = ["new.person@example.org", "a.nowak@example.org"];

        private static readonly string[] ResentFirst = ["b.nowak@example.org", "a.nowak@example.org"];

        private DateTimeOffset now;

        private Organization organization;

        private InvitationSummary invitation;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationInvitationService> invitationService;

        private FakeTimeProvider timeProvider;

        private Mock<ILogger<PendingInvitationsViewModel>> logger;

        private Mock<ILogger<CancelInvitationDialogViewModel>> cancelLogger;

        private SynchronizationContext testContext;

        private Mock<IInviteMemberDialogViewModel> invite;

        private Subject<InvitationSummary> invited;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.invitation = new InvitationSummary(Guid.NewGuid(), "a.nowak@example.org", OrganizationMembershipRole.Member, new User { Id = Guid.NewGuid(), UserName = "Jean Dupont", Email = "j.dupont@example.org" }, this.now.UtcDateTime.AddDays(-2), this.now.UtcDateTime.AddDays(5));
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.invitationService = new Mock<IOrganizationInvitationService>(MockBehavior.Strict);
            this.timeProvider = new FakeTimeProvider(this.now);
            this.logger = new Mock<ILogger<PendingInvitationsViewModel>>();
            this.cancelLogger = new Mock<ILogger<CancelInvitationDialogViewModel>>();
            this.invited = new Subject<InvitationSummary>();
            this.invite = new Mock<IInviteMemberDialogViewModel>();
            this.invite.SetupGet(model => model.Results).Returns(this.invited);
        }

        [TearDown]
        public void TearDown()
        {
            this.invited.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [Test]
        public void VerifyInvitationsAreLoadedAndToldInWords()
        {
            this.SetUpPending([this.invitation, this.invitation with { ExpiresOn = this.now.UtcDateTime.AddDays(-1) }]);

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.Rows, Has.Count.EqualTo(2));
                Assert.That(viewModel.Rows[0].InvitedIdentity, Is.EqualTo("a.nowak@example.org"));
                Assert.That(viewModel.Rows[0].Details, Is.EqualTo("Invited as Member · Sent 2 days ago by j.dupont@example.org · Expires 5 days from now"));
                Assert.That(viewModel.Rows[1].Details, Does.EndWith("Expires yesterday"));
            }
        }

        [Test]
        public void VerifyAnInvitationSentThroughTheDialogJoinsTheTopOfTheList()
        {
            this.SetUpPending([this.invitation]);
            var sent = this.invitation with { Id = Guid.NewGuid(), InvitedIdentity = "new.person@example.org" };

            using var viewModel = this.CreateViewModel();
            this.invited.OnNext(sent);

            Assert.That(viewModel.Rows.Select(row => row.InvitedIdentity), Is.EqualTo(SentFirst));
        }

        [Test]
        public void VerifyAnInvitationSentWhileTheListLoadsIsNotInsertedTwice()
        {
            var answer = new TaskCompletionSource<ErrorOr<IReadOnlyList<InvitationSummary>>>();
            this.invitationService.Setup(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            using var viewModel = this.CreateViewModel();
            this.invited.OnNext(this.invitation);
            var rowsWhileLoading = viewModel.Rows.Count;
            answer.SetResult(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>([this.invitation]));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rowsWhileLoading, Is.Zero);
                Assert.That(viewModel.Rows, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyResendingRenewsTheRowAndARefusalStaysOnIt()
        {
            this.SetUpPending([this.invitation]);
            var renewed = this.invitation with { ExpiresOn = this.now.UtcDateTime.AddDays(7) };
            this.invitationService.SetupSequence(service => service.ResendInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(renewed)
                .ReturnsAsync(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));

            using var viewModel = this.CreateViewModel();
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]).ToTask();
            var renewedDetails = viewModel.Rows[0].Details;
            var errorsAfterSuccess = viewModel.ResendErrors.Count;
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(renewedDetails, Does.EndWith("Expires 7 days from now"));
                Assert.That(errorsAfterSuccess, Is.Zero);
                Assert.That(viewModel.ResendErrors[this.invitation.Id].Description, Is.EqualTo("Refused."));
                Assert.That(viewModel.ResendingInvitationId, Is.Null);
            }
        }

        [Test]
        public async Task VerifyAThrowingResendShowsTheFailureOnTheRowAndFreesTheActions()
        {
            this.SetUpPending([this.invitation]);
            this.invitationService.Setup(service => service.ResendInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Down."));

            using var viewModel = this.CreateViewModel();
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.ResendErrors[this.invitation.Id].Description, Is.EqualTo("The invitation could not be sent again. Try again later."));
                Assert.That(viewModel.ResendingInvitationId, Is.Null);
                Assert.That(viewModel.CanAct, Is.True);
                Assert.That(viewModel.Rows, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyAResentRowMovesToTheTopAndNoCancellationStartsWhileItRuns()
        {
            var second = this.invitation with { Id = Guid.NewGuid(), InvitedIdentity = "b.nowak@example.org" };
            this.SetUpPending([this.invitation, second]);
            var answer = new TaskCompletionSource<ErrorOr<InvitationSummary>>();
            this.invitationService.Setup(service => service.ResendInvitationAsync(second.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            using var viewModel = this.CreateViewModel();
            var running = viewModel.ResendCommand.Execute(viewModel.Rows[1]).ToTask();
            var whileRunning = (viewModel.CanAct, viewModel.ResendingInvitationId, await viewModel.AskCancelCommand.CanExecute.FirstAsync());
            answer.SetResult(second with { ExpiresOn = this.now.UtcDateTime.AddDays(7) });
            await running;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileRunning, Is.EqualTo((false, (Guid?)second.Id, false)));
                Assert.That(viewModel.CanAct, Is.True);
                Assert.That(viewModel.Rows.Select(row => row.InvitedIdentity), Is.EqualTo(ResentFirst));
            }
        }

        [TestCase(false, 0, false)]
        [TestCase(true, 1, true)]
        public async Task VerifyTheConfirmationCancelsTheInvitationAndNoResendStartsWhileItIsOpen(bool refused, int expectedRows, bool expectedOpen)
        {
            this.SetUpPending([this.invitation]);
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(refused ? Error.Forbidden(ErrorCodes.Forbidden, "Refused.") : this.invitation.Id);

            using var viewModel = this.CreateViewModel();
            await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]).ToTask();
            var whileOpen = (viewModel.Cancel.Subject?.Id, viewModel.CanAct);
            await viewModel.Cancel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileOpen, Is.EqualTo(((Guid?)this.invitation.Id, false)));
                Assert.That(viewModel.Rows, Has.Count.EqualTo(expectedRows));
                Assert.That(viewModel.Cancel.IsOpen, Is.EqualTo(expectedOpen));
                Assert.That(viewModel.Cancel.DialogError?.Description, Is.EqualTo(refused ? "Refused." : null));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyAnInvitationNoLongerPendingReloadsTheList(bool resend)
        {
            var gone = Error.NotFound(ErrorCodes.NotFound, "Gone.");
            this.invitationService.SetupSequence(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>([this.invitation]))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>(Array.Empty<InvitationSummary>()));
            this.invitationService.Setup(service => service.ResendInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(gone);
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(gone);

            using var viewModel = this.CreateViewModel();

            if (resend)
            {
                await viewModel.ResendCommand.Execute(viewModel.Rows[0]).ToTask();
            }
            else
            {
                await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]).ToTask();
                await viewModel.Cancel.SubmitCommand.Execute().ToTask();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.Rows, Is.Empty);
                Assert.That(viewModel.ResendErrors, Is.Empty);
                Assert.That(viewModel.Cancel.IsOpen, Is.False);
                this.invitationService.Verify(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        private void SetUpPending(InvitationSummary[] pending)
        {
            this.invitationService.Setup(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>(pending));
        }

        private PendingInvitationsViewModel CreateViewModel()
        {
            return new PendingInvitationsViewModel(this.context.Object, this.invitationService.Object, this.timeProvider, this.logger.Object, () => this.invite.Object, () => new CancelInvitationDialogViewModel(this.invitationService.Object, this.cancelLogger.Object));
        }
    }
}
