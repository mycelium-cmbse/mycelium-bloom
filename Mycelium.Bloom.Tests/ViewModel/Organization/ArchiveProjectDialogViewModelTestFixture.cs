// ------------------------------------------------------------------------------------------------
// <copyright file="ArchiveProjectDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    [TestFixture]
    public sealed class ArchiveProjectDialogViewModelTestFixture
    {
        private Mock<IOrganizationProjectService> projectService;

        private FunctionalProject project;

        private ProjectRowViewModel row;

        [SetUp]
        public void SetUp()
        {
            this.projectService = new Mock<IOrganizationProjectService>(MockBehavior.Strict);
            this.project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora Orbiter", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
            this.row = new ProjectRowViewModel(this.project, new ProjectAccess(this.project.Id, true, true), DateTimeOffset.UtcNow, "orbital-systems");
        }

        [Test]
        public async Task VerifyConfirmingArchivesTheProjectAndClosesTheDialog()
        {
            var archivedProject = new FunctionalProject { Id = this.project.Id, Name = this.project.Name, Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Archived, UpdatedOn = DateTime.UtcNow };
            this.projectService
                .Setup(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>()))
                .ReturnsAsync(archivedProject);
            var published = new List<FunctionalProject>();

            using var viewModel = this.CreateViewModel();
            using var subscription = viewModel.Archived.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var openedFor = viewModel.Project;
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(openedFor, Is.SameAs(this.row));
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(published, Is.EqualTo(new[] { archivedProject }));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyARefusalOrFailureKeepsTheDialogOpenWithTheError(bool refused)
        {
            var setup = this.projectService.Setup(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>()));

            if (refused)
            {
                setup.ReturnsAsync(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));
            }
            else
            {
                setup.ThrowsAsync(new InvalidOperationException("Down."));
            }

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            await viewModel.ConfirmCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Errors, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyASecondConfirmWhileArchivingSendsNothing()
        {
            var pending = new TaskCompletionSource<ErrorOr<FunctionalProject>>();
            this.projectService.Setup(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>())).Returns(pending.Task);

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            var first = viewModel.ConfirmCommand.Execute().ToTask();
            var second = viewModel.ConfirmCommand.Execute().ToTask();
            pending.SetResult(this.project);
            await Task.WhenAll(first, second);

            this.projectService.Verify(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task VerifyOpeningAgainClearsThePreviousRefusal()
        {
            this.projectService
                .Setup(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Down."));

            using var viewModel = this.CreateViewModel();
            await viewModel.OpenCommand.Execute(this.row).ToTask();
            await viewModel.ConfirmCommand.Execute().ToTask();
            var refused = viewModel.Errors.Count;
            await viewModel.OpenCommand.Execute(this.row).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(refused, Is.EqualTo(1));
                Assert.That(viewModel.Errors, Is.Empty);
            }
        }

        private ArchiveProjectDialogViewModel CreateViewModel()
        {
            return new ArchiveProjectDialogViewModel(this.projectService.Object, NullLogger<ArchiveProjectDialogViewModel>.Instance);
        }
    }
}
