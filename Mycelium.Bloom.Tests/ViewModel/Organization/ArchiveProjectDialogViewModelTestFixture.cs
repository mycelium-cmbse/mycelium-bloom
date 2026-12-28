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

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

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

        [SetUp]
        public void SetUp()
        {
            this.projectService = new Mock<IOrganizationProjectService>(MockBehavior.Strict);
            this.project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora Orbiter", Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Open, UpdatedOn = DateTime.UtcNow };
        }

        [Test]
        public async Task VerifySubmittingArchivesTheProjectOfTheRowAndPublishesItInItsNewState()
        {
            var archivedProject = new FunctionalProject { Id = this.project.Id, Name = this.project.Name, Description = string.Empty, Involves = [], Lifecycle = ProjectLifecycleKind.Archived, UpdatedOn = DateTime.UtcNow };
            this.projectService.Setup(service => service.ChangeLifecycleAsync(this.project.Id, ProjectLifecycleKind.Archived, It.IsAny<CancellationToken>())).ReturnsAsync(archivedProject);
            var published = new List<FunctionalProject>();

            using var viewModel = new ArchiveProjectDialogViewModel(this.projectService.Object, NullLogger<ArchiveProjectDialogViewModel>.Instance);
            using var subscription = viewModel.Results.Subscribe(published.Add);
            await viewModel.OpenCommand.Execute(CreateRow(this.project, true)).ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { archivedProject }));
            }
        }

        [TestCase(ProjectLifecycleKind.Open, true, true)]
        [TestCase(ProjectLifecycleKind.Archived, true, false)]
        [TestCase(ProjectLifecycleKind.Open, false, false)]
        public async Task VerifyTheArchivingIsAllowedOnlyForAProjectTheAccountMayArchive(ProjectLifecycleKind lifecycle, bool mayChangeLifecycle, bool expected)
        {
            this.project.Lifecycle = lifecycle;

            using var viewModel = new ArchiveProjectDialogViewModel(this.projectService.Object, NullLogger<ArchiveProjectDialogViewModel>.Instance);
            await viewModel.OpenCommand.Execute(CreateRow(this.project, mayChangeLifecycle)).ToTask();

            Assert.That(viewModel.CanSubmit, Is.EqualTo(expected));
        }

        private static ProjectRowViewModel CreateRow(FunctionalProject source, bool mayChangeLifecycle)
        {
            return new ProjectRowViewModel(source, new ProjectAccess(source.Id, mayChangeLifecycle, true), DateTimeOffset.UtcNow, "orbital-systems");
        }
    }
}
