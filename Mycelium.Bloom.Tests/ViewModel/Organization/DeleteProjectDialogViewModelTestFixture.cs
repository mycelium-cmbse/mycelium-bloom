// ------------------------------------------------------------------------------------------------
// <copyright file="DeleteProjectDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    [TestFixture]
    public sealed class DeleteProjectDialogViewModelTestFixture
    {
        private Mock<IOrganizationProjectService> projectService;

        private ProjectRowViewModel row;

        private ProjectDeletionImpact impact;

        [SetUp]
        public void SetUp()
        {
            this.projectService = new Mock<IOrganizationProjectService>(MockBehavior.Strict);
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Thermal Reference Models", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.row = new ProjectRowViewModel(project, new ProjectAccess(project.Id, true, true), DateTimeOffset.UtcNow, "orbital-systems");
            this.impact = new ProjectDeletionImpact(2, 8, 4, ["Aurora Orbiter"], ProjectDeletionPolicy.Unrestricted, false);
        }

        [Test]
        public async Task VerifyTheProjectIsDeletedOnlyOnceItsNameIsTypedExactly()
        {
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.impact);
            this.projectService.Setup(service => service.DeleteProjectAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.row.Id);
            var published = new List<Guid>();

            using var viewModel = new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var loaded = (viewModel.IsOpen, viewModel.Impact, viewModel.IsLoadingImpact, viewModel.CanSubmit);
            await viewModel.SubmitCommand.Execute().ToTask();
            viewModel.TypedName = "thermal reference models";
            var wrongCase = viewModel.CanSubmit;
            viewModel.TypedName = "Thermal Reference Models";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loaded, Is.EqualTo((true, this.impact, false, false)));
                Assert.That(wrongCase, Is.False);
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { this.row.Id }));
                this.projectService.Verify(service => service.DeleteProjectAsync(this.row.Id, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyAFailedImpactIsLoadedAgainByTheRetryCommandAndNeverDeletes(bool refused)
        {
            var setup = this.projectService.SetupSequence(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>()));
            var failed = refused ? setup.ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Down.")) : setup.ThrowsAsync(new InvalidOperationException("Down."));
            failed.ReturnsAsync(this.impact);

            using var viewModel = new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var afterFailure = (viewModel.Impact, viewModel.DialogError.HasValue, viewModel.ImpactLoadFailed, viewModel.CanRetry, viewModel.CanSubmit);
            await viewModel.RetryCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterFailure, Is.EqualTo(((ProjectDeletionImpact)null, true, true, true, false)));
                Assert.That(viewModel.Impact, Is.EqualTo(this.impact));
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.CanRetry, Is.False);
                this.projectService.Verify(service => service.DeleteProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyADeletionTheServerBlocksCannotBeSubmittedEvenWithTheNameTyped()
        {
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.impact with { Policy = ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, IsBlocked = true });

            using var viewModel = new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            viewModel.TypedName = "Thermal Reference Models";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanSubmit, Is.False);
                Assert.That(viewModel.IsOpen, Is.True);
                this.projectService.Verify(service => service.DeleteProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyARowTheAccountMayNotDeleteCannotBeSubmittedAndReopeningClearsTheTypedName()
        {
            var other = new FunctionalProject { Id = Guid.NewGuid(), Name = "Lunar Relay", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            var forbidden = new ProjectRowViewModel(other, new ProjectAccess(other.Id, true, false), DateTimeOffset.UtcNow, "orbital-systems");
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this.impact);

            using var viewModel = new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            viewModel.TypedName = "Thermal Reference Models";
            var allowed = viewModel.CanSubmit;
            await viewModel.CloseCommand.Execute().ToTask();
            await viewModel.OpenCommand.Execute(forbidden).ToTask();
            var cleared = viewModel.TypedName;
            viewModel.TypedName = "Lunar Relay";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(allowed, Is.True);
                Assert.That(cleared, Is.Empty);
                Assert.That(viewModel.CanSubmit, Is.False);
            }
        }

        [Test]
        public async Task VerifyClosingWhileTheImpactLoadsCancelsTheLoad()
        {
            var cancelled = false;
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).Returns((Guid _, CancellationToken token) =>
            {
                var answer = new TaskCompletionSource<ErrorOr<ProjectDeletionImpact>>();
                token.Register(() =>
                {
                    cancelled = true;
                    answer.TrySetCanceled(token);
                });
                return answer.Task;
            });

            using var viewModel = new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var loading = viewModel.IsLoadingImpact;
            await viewModel.CloseCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loading, Is.True);
                Assert.That(cancelled, Is.True);
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(viewModel.IsLoadingImpact, Is.False);
                Assert.That(viewModel.Impact, Is.Null);
            }
        }
    }
}
