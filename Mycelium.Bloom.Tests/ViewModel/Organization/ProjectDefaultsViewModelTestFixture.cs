// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDefaultsViewModelTestFixture.cs" company="Starion Group S.A.">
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
    public sealed class ProjectDefaultsViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationSettingsService> settingsService;

        private OrganizationSettings settings;

        private ProjectDefaultsViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid() };
            var context = new Mock<IOrganizationContextViewModel>();
            context.SetupGet(model => model.Organization).Returns(this.organization);
            this.settingsService = new Mock<IOrganizationSettingsService>(MockBehavior.Strict);
            this.settings = new OrganizationSettings(true, ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, true, TimeSpan.FromDays(7));
            this.viewModel = new ProjectDefaultsViewModel(context.Object, this.settings, this.settingsService.Object, NullLogger<ProjectDefaultsViewModel>.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [Test]
        public async Task VerifyOnlyAChangeCanBeSaved()
        {
            this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(this.settings with { BranchingEnabled = false });

            var unchanged = (this.viewModel.DeletionPolicy, this.viewModel.BranchingEnabled, this.viewModel.CanSave);
            await this.viewModel.SaveCommand.Execute().ToTask();
            this.viewModel.BranchingEnabled = false;
            var changed = this.viewModel.CanSave;
            await this.viewModel.SaveCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(unchanged, Is.EqualTo((ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, true, false)));
                Assert.That(changed, Is.True);
                Assert.That(this.viewModel.CanSave, Is.False);
                Assert.That(this.viewModel.Errors, Is.Empty);
                this.settingsService.Verify(service => service.UpdateSettingsAsync(this.organization.Id, new UpdateOrganizationSettingsRequest { DeletionPolicy = ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, BranchingEnabled = false }, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyAFailedSaveKeepsTheValuesUntilCancel()
        {
            this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));

            this.viewModel.DeletionPolicy = ProjectDeletionPolicy.Unrestricted;
            await this.viewModel.SaveCommand.Execute().ToTask();
            var afterTheFailure = (this.viewModel.DeletionPolicy, this.viewModel.Errors.Count, this.viewModel.CanSave);
            await this.viewModel.CancelCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterTheFailure, Is.EqualTo((ProjectDeletionPolicy.Unrestricted, 1, true)));
                Assert.That(this.viewModel.DeletionPolicy, Is.EqualTo(ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.CanSave, Is.False);
            }
        }

        [Test]
        public async Task VerifyCancelIsIgnoredDuringASaveAndTheSavedValuesAreShown()
        {
            var answer = new TaskCompletionSource<ErrorOr<OrganizationSettings>>();
            this.settingsService.Setup(service => service.UpdateSettingsAsync(this.organization.Id, It.IsAny<UpdateOrganizationSettingsRequest>(), It.IsAny<CancellationToken>())).Returns(answer.Task);
            this.viewModel.BranchingEnabled = false;

            var save = this.viewModel.SaveCommand.Execute().ToTask();
            await this.viewModel.CancelCommand.Execute().ToTask();
            var during = (this.viewModel.BranchingEnabled, this.viewModel.CanCancel);
            answer.SetResult(this.settings with { DeletionPolicy = ProjectDeletionPolicy.Unrestricted, BranchingEnabled = false });
            await save;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(during, Is.EqualTo((false, false)));
                Assert.That((this.viewModel.DeletionPolicy, this.viewModel.BranchingEnabled), Is.EqualTo((ProjectDeletionPolicy.Unrestricted, false)));
                Assert.That((this.viewModel.CanSave, this.viewModel.CanCancel), Is.EqualTo((false, true)));
            }
        }
    }
}
