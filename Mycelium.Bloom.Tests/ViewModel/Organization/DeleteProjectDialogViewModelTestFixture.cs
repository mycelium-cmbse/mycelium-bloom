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
            this.impact = new ProjectDeletionImpact(2, 8, 4, ["Aurora Orbiter"], ProjectDeletionPolicy.Unrestricted);
        }

        [Test]
        public async Task VerifyOpeningLoadsTheImpactThenConfirmingDeletesTheProject()
        {
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.impact);
            this.projectService.Setup(service => service.DeleteProjectAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.row.Id);
            var published = new List<Guid>();

            using var viewModel = this.CreateViewModel();
            using var subscription = viewModel.Deleted.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var loaded = (viewModel.IsOpen, viewModel.Impact, viewModel.IsLoadingImpact, viewModel.CanConfirm);
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loaded, Is.EqualTo((true, this.impact, false, true)));
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { this.row.Id }));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyAFailedImpactOffersToLoadItAgain(bool refused)
        {
            var setup = this.projectService.SetupSequence(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>()));
            var failed = refused ? setup.ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Down.")) : setup.ThrowsAsync(new InvalidOperationException("Down."));
            failed.ReturnsAsync(this.impact);

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var afterFailure = (viewModel.Impact, viewModel.Errors.Count, viewModel.IsOpen, viewModel.ImpactLoadFailed, viewModel.CanConfirm);
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterFailure, Is.EqualTo(((ProjectDeletionImpact)null, 1, true, true, true)));
                Assert.That(viewModel.Impact, Is.EqualTo(this.impact));
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.ImpactLoadFailed, Is.False);
                this.projectService.Verify(service => service.DeleteProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyARefusedOrFailedDeletionKeepsTheDialogOpenWithTheError(bool refused)
        {
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.impact);
            var setup = this.projectService.Setup(service => service.DeleteProjectAsync(this.row.Id, It.IsAny<CancellationToken>()));

            if (refused)
            {
                setup.ReturnsAsync(Error.Conflict(ErrorCodes.Conflict, "In use."));
            }
            else
            {
                setup.ThrowsAsync(new InvalidOperationException("Down."));
            }

            var published = new List<Guid>();

            using var viewModel = this.CreateViewModel();
            using var subscription = viewModel.Deleted.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.Errors, Has.Count.EqualTo(1));
                Assert.That(viewModel.Errors[0].Description, Is.EqualTo(refused ? "In use." : "The request failed."));
                Assert.That(published, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyABlockedDeletionCannotBeConfirmed()
        {
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.impact with { Policy = ProjectDeletionPolicy.BlockedWhenAnyVersionUsed });

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.CanConfirm, Is.False);
                Assert.That(viewModel.IsOpen, Is.True);
                this.projectService.Verify(service => service.DeleteProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyClosingWhileTheImpactLoadsCancelsTheLoad()
        {
            var cancelled = false;
            this.projectService.Setup(service => service.GetProjectDeletionImpactAsync(this.row.Id, It.IsAny<CancellationToken>())).Returns((Guid _, CancellationToken token) =>
            {
                var answer = new TaskCompletionSource<ErrorOr<ProjectDeletionImpact>>();
                token.Register(() => { cancelled = true; answer.TrySetCanceled(token); });
                return answer.Task;
            });

            using var viewModel = this.CreateViewModel();
            var opening = viewModel.OpenCommand.Execute(this.row).ToTask();
            var loading = viewModel.IsLoadingImpact;
            viewModel.IsOpen = false;
            await opening;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loading, Is.True);
                Assert.That(cancelled, Is.True);
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(viewModel.IsLoadingImpact, Is.False);
                Assert.That(viewModel.Impact, Is.Null);
            }
        }

        private DeleteProjectDialogViewModel CreateViewModel()
        {
            return new DeleteProjectDialogViewModel(this.projectService.Object, NullLogger<DeleteProjectDialogViewModel>.Instance);
        }
    }
}
