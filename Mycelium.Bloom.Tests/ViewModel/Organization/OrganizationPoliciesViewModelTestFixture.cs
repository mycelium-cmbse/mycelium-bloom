// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationPoliciesViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Organization
{
    using System;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Organization;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class OrganizationPoliciesViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationSettingsService> settingsService;

        private OrganizationSettings settings;

        private OrganizationPoliciesViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid() };
            var context = new Mock<IOrganizationContextViewModel>();
            context.SetupGet(model => model.Organization).Returns(this.organization);
            this.settingsService = new Mock<IOrganizationSettingsService>(MockBehavior.Strict);
            this.settings = new OrganizationSettings(true, ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, true, TimeSpan.FromDays(7));
            this.viewModel = new OrganizationPoliciesViewModel(context.Object, this.settings, this.settingsService.Object, NullLogger<OrganizationPoliciesViewModel>.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [Test]
        public async Task VerifyASwitchMovesAtOnceAndIgnoresAnotherWhileItIsSaved()
        {
            var answer = new TaskCompletionSource<ErrorOr<OrganizationSettings>>();
            this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>())).Returns(answer.Task);

            var save = this.viewModel.ChangeMembersCanCreateProjectsCommand.Execute(false).ToTask();
            var during = (this.viewModel.MembersCanCreateProjects, this.viewModel.IsBusy);
            var notified = 0;
            this.viewModel.PropertyChanged += (_, change) => notified += change.PropertyName == nameof(this.viewModel.MembersCanCreateProjects) ? 1 : 0;
            await this.viewModel.ChangeMembersCanCreateProjectsCommand.Execute(true).ToTask();
            var notifiedByTheSecond = notified;
            answer.SetResult(this.settings with { MembersCanCreateProjects = false });
            await save;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(during, Is.EqualTo((false, true)));
                Assert.That(notifiedByTheSecond, Is.EqualTo(1));
                Assert.That(this.viewModel.MembersCanCreateProjects, Is.False);
                Assert.That(this.viewModel.IsBusy, Is.False);
                Assert.That(this.viewModel.Errors, Is.Empty);
                this.settingsService.Verify(service => service.UpdateSettingsAsync(this.organization.Id, new UpdateOrganizationSettingsRequest { MembersCanCreateProjects = false }, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyAFailedSavePutsTheSwitchBack(bool refused)
        {
            var update = this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>()));

            if (refused)
            {
                update.ReturnsAsync(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));
            }
            else
            {
                update.ThrowsAsync(new InvalidOperationException("Down."));
            }

            await this.viewModel.ChangeMembersCanCreateProjectsCommand.Execute(false).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.MembersCanCreateProjects, Is.True);
                Assert.That(this.viewModel.IsBusy, Is.False);
                Assert.That(this.viewModel.Errors[0].Description, Is.EqualTo(refused ? "Refused." : "The settings could not be saved. Try again later."));
            }
        }

        [Test]
        public async Task VerifyClosingThePageCancelsTheSave()
        {
            var token = CancellationToken.None;
            this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>()))
                .Returns(async (Guid _, UpdateOrganizationSettingsRequest _, CancellationToken cancellationToken) =>
                {
                    token = cancellationToken;
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    return this.settings;
                });

            var save = this.viewModel.ChangeMembersCanCreateProjectsCommand.Execute(false).ToTask();
            this.viewModel.Dispose();
            await save.WaitAsync(TimeSpan.FromSeconds(5));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(token.IsCancellationRequested, Is.True);
                Assert.That(this.viewModel.Errors, Is.Empty);
            }
        }
    }
}
