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
            this.invited = new Subject<InvitationSummary>();
            this.invite = new Mock<IInviteMemberDialogViewModel>();
            this.invite.SetupGet(model => model.Invited).Returns(this.invited);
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
            this.invitationService.Setup(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>([this.invitation, this.invitation with { ExpiresOn = this.now.UtcDateTime.AddDays(-1) }]));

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
        public async Task VerifyResendingRenewsTheRowAndAFailureStaysOnIt()
        {
            this.SetUpPending([this.invitation]);
            var renewed = this.invitation with { ExpiresOn = this.now.UtcDateTime.AddDays(7) };
            this.invitationService.SetupSequence(service => service.ResendInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(renewed)
                .ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Down."));

            using var viewModel = this.CreateViewModel();
            var resending = new List<Guid?>();
            viewModel.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(viewModel.ResendingInvitationId)) { resending.Add(viewModel.ResendingInvitationId); } };
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]);
            var renewedDetails = viewModel.Rows[0].Details;
            var errorsAfterSuccess = viewModel.ResendErrors.Count;
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(renewedDetails, Does.EndWith("Expires 7 days from now"));
                Assert.That(errorsAfterSuccess, Is.Zero);
                Assert.That(viewModel.ResendErrors[this.invitation.Id].Code, Is.EqualTo(ErrorCodes.Unavailable));
                Assert.That(viewModel.BusyInvitationId, Is.Null);
                Assert.That(resending, Does.Contain(this.invitation.Id));
            }
        }

        [TestCase(false, 0, 0)]
        [TestCase(true, 1, 1)]
        public async Task VerifyCancellingRemovesTheRowOrKeepsTheConfirmationOpenOnFailure(bool fails, int expectedRows, int expectedErrors)
        {
            this.SetUpPending([this.invitation]);
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(fails ? Error.Unexpected(ErrorCodes.Unavailable, "Down.") : this.invitation.Id);

            using var viewModel = this.CreateViewModel();
            await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]);
            var askedFor = viewModel.InvitationToCancel?.Id;
            await viewModel.ConfirmCancelCommand.Execute();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(askedFor, Is.EqualTo(this.invitation.Id));
                Assert.That(viewModel.Rows, Has.Count.EqualTo(expectedRows));
                Assert.That(viewModel.CancelErrors, Has.Count.EqualTo(expectedErrors));
                Assert.That(viewModel.InvitationToCancel is not null, Is.EqualTo(fails));
            }
        }

        [Test]
        public async Task VerifyAnInvitationThatNoLongerExistsReloadsTheListAndClosesTheConfirmation()
        {
            this.SetUpPending([this.invitation]);
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "Gone."));

            using var viewModel = this.CreateViewModel();
            await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]);
            await viewModel.ConfirmCancelCommand.Execute();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.InvitationToCancel, Is.Null);
                Assert.That(viewModel.CancelErrors, Is.Empty);
                this.invitationService.Verify(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [Test]
        public async Task VerifyAResentRowMovesToTheTopAndBlocksOtherActionsWhileItRuns()
        {
            var second = this.invitation with { Id = Guid.NewGuid(), InvitedIdentity = "b.nowak@example.org" };
            this.SetUpPending([this.invitation, second]);
            var answer = new TaskCompletionSource<ErrorOr<InvitationSummary>>();
            this.invitationService.Setup(service => service.ResendInvitationAsync(second.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            using var viewModel = this.CreateViewModel();
            var running = viewModel.ResendCommand.Execute(viewModel.Rows[1]).ToTask();
            var canActWhileRunning = viewModel.CanAct;
            answer.SetResult(second with { ExpiresOn = this.now.UtcDateTime.AddDays(7) });
            await running;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(canActWhileRunning, Is.False);
                Assert.That(viewModel.CanAct, Is.True);
                Assert.That(viewModel.Rows.Select(row => row.InvitedIdentity), Is.EqualTo(ResentFirst));
            }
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
        public async Task VerifyASecondReloadCancelsTheReloadThatStillRuns()
        {
            var second = this.invitation with { Id = Guid.NewGuid(), InvitedIdentity = "b.nowak@example.org" };
            var tokens = new List<CancellationToken>();
            var answers = new Queue<Task<ErrorOr<IReadOnlyList<InvitationSummary>>>>([Task.FromResult(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>([this.invitation, second])), new TaskCompletionSource<ErrorOr<IReadOnlyList<InvitationSummary>>>().Task, new TaskCompletionSource<ErrorOr<IReadOnlyList<InvitationSummary>>>().Task]);
            this.invitationService.Setup(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>())).Callback<Guid, CancellationToken>((_, token) => tokens.Add(token)).Returns(() => answers.Dequeue());
            this.invitationService.Setup(service => service.ResendInvitationAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "Gone."));

            using var viewModel = this.CreateViewModel();
            await viewModel.ResendCommand.Execute(viewModel.Rows[0]);
            await viewModel.ResendCommand.Execute(viewModel.Rows[1]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tokens, Has.Count.EqualTo(3));
                Assert.That(tokens[1].IsCancellationRequested, Is.True);
                Assert.That(tokens[2].IsCancellationRequested, Is.False);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyAThrowingActionShowsTheFailureAndFreesTheRow(bool resend)
        {
            this.SetUpPending([this.invitation]);
            this.invitationService.Setup(service => service.ResendInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Down."));
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Down."));

            using var viewModel = this.CreateViewModel();

            if (resend)
            {
                await viewModel.ResendCommand.Execute(viewModel.Rows[0]);
            }
            else
            {
                await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]);
                await viewModel.ConfirmCancelCommand.Execute();
            }

            var error = resend ? viewModel.ResendErrors[this.invitation.Id] : viewModel.CancelErrors.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(error.Description, Is.EqualTo("The action on the invitation failed."));
                Assert.That(viewModel.BusyInvitationId, Is.Null);
                Assert.That(viewModel.CanAct, Is.True);
                Assert.That(viewModel.Rows, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyTheConfirmationStaysWhileTheCancellationRuns()
        {
            this.SetUpPending([this.invitation]);
            var answer = new TaskCompletionSource<ErrorOr<Guid>>();
            this.invitationService.Setup(service => service.CancelInvitationAsync(this.invitation.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            using var viewModel = this.CreateViewModel();
            await viewModel.AskCancelCommand.Execute(viewModel.Rows[0]);
            var running = viewModel.ConfirmCancelCommand.Execute().ToTask();
            viewModel.InvitationToCancel = null;
            var whileRunning = (viewModel.InvitationToCancel?.Id, viewModel.BusyInvitationId, viewModel.ResendingInvitationId);
            answer.SetResult(this.invitation.Id);
            await running;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileRunning, Is.EqualTo(((Guid?)this.invitation.Id, (Guid?)this.invitation.Id, (Guid?)null)));
                Assert.That(viewModel.InvitationToCancel, Is.Null);
                Assert.That(viewModel.Rows, Is.Empty);
            }
        }

        private void SetUpPending(InvitationSummary[] pending)
        {
            this.invitationService.Setup(service => service.GetPendingInvitationsAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<InvitationSummary>>(pending));
        }

        private PendingInvitationsViewModel CreateViewModel()
        {
            return new PendingInvitationsViewModel(this.context.Object, this.invitationService.Object, this.timeProvider, this.logger.Object, () => this.invite.Object);
        }
    }
}
