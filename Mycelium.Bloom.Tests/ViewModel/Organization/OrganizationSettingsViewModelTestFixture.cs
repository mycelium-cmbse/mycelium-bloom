// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationSettingsViewModelTestFixture.cs" company="Starion Group S.A.">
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
    public sealed class OrganizationSettingsViewModelTestFixture
    {
        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationSettingsService> settingsService;

        private Mock<IOrganizationPoliciesViewModel> policies;

        private Mock<IProjectDefaultsViewModel> projectDefaults;

        private OrganizationSettings settings;

        private SettingsSectionFactories sections;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid() };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.settingsService = new Mock<IOrganizationSettingsService>(MockBehavior.Strict);
            this.policies = new Mock<IOrganizationPoliciesViewModel>();
            this.projectDefaults = new Mock<IProjectDefaultsViewModel>();
            this.settings = new OrganizationSettings(true, ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, true, TimeSpan.FromDays(7));
            this.sections = new SettingsSectionFactories(read => read == this.settings ? this.policies.Object : null, read => read == this.settings ? this.projectDefaults.Object : null);
        }

        [Test]
        public async Task VerifyTheCardsAreBuiltOnceFromTheSettingsRead()
        {
            var answer = new TaskCompletionSource<ErrorOr<OrganizationSettings>>();
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            var viewModel = new OrganizationSettingsViewModel(this.context.Object, this.settingsService.Object, this.sections, NullLogger<OrganizationSettingsViewModel>.Instance);
            var whileReading = (viewModel.IsBusy, viewModel.Policies);
            answer.SetResult(this.settings);
            Assert.That(() => viewModel.IsBusy, Is.False.After(5000, 10));
            await viewModel.RetryCommand.Execute().ToTask();
            viewModel.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileReading, Is.EqualTo((true, (IOrganizationPoliciesViewModel)null)));
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.Policies, Is.SameAs(this.policies.Object));
                Assert.That(viewModel.ProjectDefaults, Is.SameAs(this.projectDefaults.Object));
                this.settingsService.Verify(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>()), Times.Once);
                this.policies.Verify(model => model.Dispose(), Times.Once);
                this.projectDefaults.Verify(model => model.Dispose(), Times.Once);
            }
        }

        [Test]
        public void VerifyClosingThePageDropsTheAnswer()
        {
            var token = CancellationToken.None;
            var answer = new TaskCompletionSource<ErrorOr<OrganizationSettings>>();
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .Callback((Guid _, CancellationToken cancellationToken) => token = cancellationToken)
                .Returns(answer.Task);

            var viewModel = new OrganizationSettingsViewModel(this.context.Object, this.settingsService.Object, this.sections, NullLogger<OrganizationSettingsViewModel>.Instance);
            Assert.That(() => token.CanBeCanceled, Is.True.After(5000, 10));
            viewModel.Dispose();
            answer.SetResult(this.settings);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(token.IsCancellationRequested, Is.True);
                Assert.That(() => viewModel.Policies, Is.Null.After(100));
                Assert.That(viewModel.Errors, Is.Empty);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyAFailedReadCanBeTriedAgain(bool refused)
        {
            var read = this.settingsService.SetupSequence(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>()));
            read = refused ? read.ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Unavailable.")) : read.ThrowsAsync(new InvalidOperationException("Down."));
            read.ReturnsAsync(this.settings);

            using var viewModel = new OrganizationSettingsViewModel(this.context.Object, this.settingsService.Object, this.sections, NullLogger<OrganizationSettingsViewModel>.Instance);
            Assert.That(() => viewModel.IsBusy, Is.False.After(5000, 10));
            var message = viewModel.Errors[0].Description;
            var cards = viewModel.Policies;
            var showsNothing = false;
            viewModel.PropertyChanged += (_, _) => showsNothing |= !viewModel.IsBusy && viewModel.Errors.Count == 0 && viewModel.Policies is null;
            await viewModel.RetryCommand.Execute().ToTask();
            Assert.That(() => viewModel.Policies, Is.Not.Null.After(5000, 10));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(message, Is.EqualTo(refused ? "Unavailable." : "The settings of this organization could not be loaded. Try again later."));
                Assert.That(cards, Is.Null);
                Assert.That(showsNothing, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
            }
        }
    }
}
