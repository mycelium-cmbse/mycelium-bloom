// ------------------------------------------------------------------------------------------------
// <copyright file="InviteMemberDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class InviteMemberDialogViewModelTestFixture
    {
        private static readonly object[] Refusals =
        [
            new object[] { new[] { Error.Conflict(ErrorCodes.Conflict, "Refused.") }, null, "Refused." },
            new object[] { new[] { Error.Conflict(ErrorCodes.Conflict, "The person is already a member.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Identity }) }, "The person is already a member.", null },
            new object[] { new[] { Error.Conflict(ErrorCodes.Conflict, "The person is already invited.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Identity }), Error.Forbidden(ErrorCodes.Forbidden, "Refused.") }, "The person is already invited.", "Refused." },
            new object[] { new[] { Error.Forbidden(ErrorCodes.Forbidden, "Refused.") }, null, "Refused." }
        ];

        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationInvitationService> invitationService;

        private Mock<ILogger<InviteMemberDialogViewModel>> logger;

        private Mock<IOrganizationSettingsService> settingsService;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.invitationService = new Mock<IOrganizationInvitationService>(MockBehavior.Strict);
            this.logger = new Mock<ILogger<InviteMemberDialogViewModel>>();
            this.settingsService = new Mock<IOrganizationSettingsService>(MockBehavior.Strict);
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationSettings(true, TimeSpan.FromDays(7)));
        }

        [TestCase(new string[0], false, null)]
        [TestCase(new[] { " new.person@example.org " }, true, null)]
        [TestCase(new[] { "l.moreau" }, true, null)]
        [TestCase(new[] { "not an email@" }, false, "Enter a valid email address or username.")]
        [TestCase(new[] { "l.moreau", "" }, false, "Enter an email address or a username.")]
        public async Task VerifyIdentityIsValidated(string[] typed, bool expectedCanSend, string expectedError)
        {
            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute().ToTask();

            foreach (var text in typed)
            {
                viewModel.Identity = text;
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanSubmit, Is.EqualTo(expectedCanSend));
                Assert.That(viewModel.IdentityError?.Description, Is.EqualTo(expectedError));
            }
        }

        [Test]
        public async Task VerifyOpeningAgainShowsNoErrorOfAnIdentityLeftEmpty()
        {
            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Identity = "l";
            viewModel.Identity = string.Empty;
            var beforeClosing = viewModel.IdentityError;
            await viewModel.CloseCommand.Execute().ToTask();
            await viewModel.OpenCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(beforeClosing, Is.Not.Null);
                Assert.That(viewModel.IdentityError, Is.Null);
            }
        }

        [Test]
        public async Task VerifySendingPublishesTheInvitationAndCloses()
        {
            var expectedRequest = new InviteMemberRequest("new.person@example.org", "Welcome");
            var invitation = new InvitationSummary(Guid.NewGuid(), "new.person@example.org", OrganizationMembershipRole.Member, new User { Id = Guid.NewGuid(), UserName = "Jean Dupont", Email = "admin@example.org" }, new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc));
            this.invitationService
                .Setup(service => service.InviteMemberAsync(this.organization.Id, expectedRequest, It.IsAny<CancellationToken>()))
                .ReturnsAsync(invitation);
            var published = new List<InvitationSummary>();

            using var viewModel = this.CreateViewModel();
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Identity = " new.person@example.org";
            viewModel.Message = "Welcome ";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { invitation }));
                this.invitationService.Verify(service => service.InviteMemberAsync(this.organization.Id, expectedRequest, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [TestCaseSource(nameof(Refusals))]
        public async Task VerifyRefusalKeepsTheDialogOpenUntilTheIdentityChanges(Error[] refusal, string expectedIdentityError, string expectedDialogError)
        {
            this.invitationService.Setup(service => service.InviteMemberAsync(this.organization.Id, It.IsAny<InviteMemberRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<InvitationSummary>)refusal.ToList());

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Identity = "a.nowak@example.org";
            await viewModel.SubmitCommand.Execute().ToTask();
            var identityError = viewModel.IdentityError?.Description;
            var dialogError = viewModel.DialogError?.Description;
            viewModel.Identity = "b.nowak@example.org";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(identityError, Is.EqualTo(expectedIdentityError));
                Assert.That(dialogError, Is.EqualTo(expectedDialogError));
                Assert.That(viewModel.IdentityError, Is.Null);
                Assert.That(viewModel.DialogError?.Description, Is.EqualTo(expectedDialogError));
            }
        }

        [TestCase(false, 7)]
        [TestCase(true, null)]
        public void VerifyTheLifetimeComesFromTheOrganizationSettings(bool refused, int? expectedDays)
        {
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(refused ? (ErrorOr<OrganizationSettings>)Error.Forbidden(ErrorCodes.Forbidden, "Refused.") : new OrganizationSettings(true, TimeSpan.FromDays(7)));

            using var viewModel = this.CreateViewModel();

            Assert.That(viewModel.InvitationLifetimeDays, Is.EqualTo(expectedDays));
        }

        [Test]
        public async Task VerifyFailedRequestShowsTheFailure()
        {
            this.invitationService.Setup(service => service.InviteMemberAsync(this.organization.Id, It.IsAny<InviteMemberRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Down."));

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Identity = "a.nowak@example.org";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.Errors, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyRunningRequestKeepsTheDialogOpen()
        {
            var answer = new TaskCompletionSource<ErrorOr<InvitationSummary>>();
            this.invitationService
                .Setup(service => service.InviteMemberAsync(this.organization.Id, It.IsAny<InviteMemberRequest>(), It.IsAny<CancellationToken>()))
                .Returns(answer.Task);

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute().ToTask();
            viewModel.Identity = "new.person@example.org";
            var running = viewModel.SubmitCommand.Execute().ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();
            await viewModel.CloseCommand.Execute().ToTask();
            var openWhileSending = viewModel.IsOpen;
            answer.SetResult(Error.Unexpected(ErrorCodes.Unavailable, "Down."));
            await running;

            Assert.That(openWhileSending, Is.True);
            this.invitationService.Verify(service => service.InviteMemberAsync(this.organization.Id, It.IsAny<InviteMemberRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        private InviteMemberDialogViewModel CreateViewModel()
        {
            return new InviteMemberDialogViewModel(this.context.Object, this.invitationService.Object, this.settingsService.Object, this.logger.Object);
        }
    }
}
