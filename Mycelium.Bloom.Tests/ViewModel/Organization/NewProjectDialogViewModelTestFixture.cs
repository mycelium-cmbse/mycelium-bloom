// ------------------------------------------------------------------------------------------------
// <copyright file="NewProjectDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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

    using Microsoft.Extensions.Logging.Abstractions;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class NewProjectDialogViewModelTestFixture
    {
        private static readonly Error Unavailable = Error.Unexpected(ErrorCodes.Unavailable, "Down.");

        private static readonly Error NameTaken = Error.Conflict(ErrorCodes.Conflict, "Taken.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Name });

        private static readonly object[] Refusals =
        [
            new object[] { NameTaken, true },
            new object[] { Error.Forbidden(ErrorCodes.Forbidden, "Refused."), false },
            new object[] { Unavailable, false },
            new object[] { Error.Validation(ErrorCodes.Validation, "Choose another branch.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = "branch" }), false }
        ];

        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationProjectService> projectService;

        private Mock<IOrganizationSettingsService> settingsService;

        private NewProjectDialogViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.projectService = new Mock<IOrganizationProjectService>(MockBehavior.Strict);
            this.settingsService = new Mock<IOrganizationSettingsService>(MockBehavior.Strict);
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationSettings(true));
            this.viewModel = new NewProjectDialogViewModel(this.context.Object, this.projectService.Object, this.settingsService.Object, NullLogger<NewProjectDialogViewModel>.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyOpeningPresetsBranchingFromTheOrganization(bool setting)
        {
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationSettings(setting));
            this.viewModel.Name = "Left over";
            this.viewModel.Description = "Left over";
            this.viewModel.Mode = ProjectMode.Concurrent;

            await this.viewModel.OpenCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsOpen, Is.True);
                Assert.That(this.viewModel.Name, Is.Empty);
                Assert.That(this.viewModel.Description, Is.Empty);
                Assert.That(this.viewModel.Mode, Is.EqualTo(ProjectMode.Regular));
                Assert.That(this.viewModel.DefaultBranch, Is.EqualTo("main"));
                Assert.That(this.viewModel.IsBranchingEnabled, Is.EqualTo(setting));
                Assert.That(this.viewModel.IsBranchingDefault, Is.EqualTo(setting));
                Assert.That(this.viewModel.OrganizationName, Is.EqualTo("Orbital Systems"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyUnreadDefaultKeepsBranchingOn(bool throws)
        {
            var read = this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>()));

            if (throws)
            {
                read.ThrowsAsync(new InvalidOperationException("Down."));
            }
            else
            {
                read.ReturnsAsync(Unavailable);
            }

            await this.viewModel.OpenCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsOpen, Is.True);
                Assert.That(this.viewModel.IsBranchingEnabled, Is.True);
            }
        }

        [TestCase("Ganymede Probe", "main", true)]
        [TestCase("  ", "main", false)]
        [TestCase("Ganymede Probe", "", false)]
        public void VerifyCreateNeedsTheNameAndTheDefaultBranch(string name, string defaultBranch, bool expected)
        {
            this.viewModel.Name = name;
            this.viewModel.DefaultBranch = defaultBranch;

            Assert.That(this.viewModel.CanCreate, Is.EqualTo(expected));
        }

        [Test]
        public async Task VerifyCreatingPublishesTheProjectAndCloses()
        {
            var project = new FunctionalProject { Id = Guid.NewGuid(), Name = "Ganymede Probe", Description = "Moon probe", CurrentMode = ProjectMode.Concurrent, Lifecycle = ProjectLifecycleKind.Preparation };
            var expectedRequest = new NewProjectRequest("Ganymede Probe", "Moon probe", ProjectMode.Concurrent, false, "trunk");
            this.projectService.Setup(service => service.CreateProjectAsync(this.organization.Id, expectedRequest, It.IsAny<CancellationToken>())).ReturnsAsync(project);
            var published = new List<FunctionalProject>();
            using var subscription = this.viewModel.Created.Subscribe(published.Add);

            await this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Name = " Ganymede Probe ";
            this.viewModel.Description = "Moon probe ";
            this.viewModel.Mode = ProjectMode.Concurrent;
            this.viewModel.IsBranchingEnabled = false;
            this.viewModel.DefaultBranch = "trunk";
            await this.viewModel.CreateCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { project }));
                Assert.That(this.viewModel.IsBusy, Is.False);
                this.projectService.Verify(service => service.CreateProjectAsync(this.organization.Id, expectedRequest, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyRunningCreationKeepsTheDialogOpen()
        {
            var answer = new TaskCompletionSource<ErrorOr<FunctionalProject>>();
            this.projectService.Setup(service => service.CreateProjectAsync(this.organization.Id, It.IsAny<NewProjectRequest>(), It.IsAny<CancellationToken>())).Returns(answer.Task);

            await this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Name = "Ganymede Probe";
            var running = this.viewModel.CreateCommand.Execute().ToTask();
            await this.viewModel.CreateCommand.Execute().ToTask();
            this.viewModel.IsOpen = false;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsBusy, Is.True);
                Assert.That(this.viewModel.CanCreate, Is.False);
                Assert.That(this.viewModel.IsOpen, Is.True);
            }

            answer.SetResult(Unavailable);
            await running;
            this.projectService.Verify(service => service.CreateProjectAsync(this.organization.Id, It.IsAny<NewProjectRequest>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [TestCaseSource(nameof(Refusals))]
        public async Task VerifyRefusalKeepsTheDialogOpen(Error refusal, bool isNameError)
        {
            this.projectService.Setup(service => service.CreateProjectAsync(this.organization.Id, It.IsAny<NewProjectRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(refusal);
            var published = 0;
            using var subscription = this.viewModel.Created.Subscribe(_ => published++);

            await this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Name = "Aurora Orbiter";
            await this.viewModel.CreateCommand.Execute().ToTask();
            var shown = (this.viewModel.NameError, this.viewModel.DialogError);
            this.viewModel.Name = "Aurora Orbiter 2";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsOpen, Is.True);
                Assert.That(published, Is.Zero);
                Assert.That(shown, Is.EqualTo(isNameError ? ((Error?)refusal, (Error?)null) : ((Error?)null, (Error?)refusal)));
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(isNameError ? 0 : 1));
                Assert.That(this.viewModel.NameError, Is.Null);
            }
        }

        [Test]
        public async Task VerifyFailedCreationShowsTheFailure()
        {
            this.projectService.Setup(service => service.CreateProjectAsync(this.organization.Id, It.IsAny<NewProjectRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Down."));

            await this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Name = "Aurora Orbiter";
            await this.viewModel.CreateCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsOpen, Is.True);
                Assert.That(this.viewModel.IsBusy, Is.False);
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyAnAnswerAfterDisposalIsIgnored()
        {
            var answer = new TaskCompletionSource<ErrorOr<FunctionalProject>>();
            this.projectService.Setup(service => service.CreateProjectAsync(this.organization.Id, It.IsAny<NewProjectRequest>(), It.IsAny<CancellationToken>())).Returns(answer.Task);
            var published = 0;
            using var subscription = this.viewModel.Created.Subscribe(_ => published++);

            await this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Name = "Aurora Orbiter";
            var running = this.viewModel.CreateCommand.Execute().ToTask();
            this.viewModel.Dispose();
            answer.SetResult(new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora Orbiter" });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(async () => await running, Throws.Nothing);
                Assert.That(published, Is.Zero);
                Assert.That(this.viewModel.IsOpen, Is.True);
                Assert.That(this.viewModel.Errors, Is.Empty);
            }
        }

        [Test]
        public void VerifyDefaultsReadAfterDisposalDoNotOpenTheDialog()
        {
            var answer = new TaskCompletionSource<ErrorOr<OrganizationSettings>>();
            this.settingsService.Setup(service => service.GetSettingsAsync(this.organization.Id, It.IsAny<CancellationToken>())).Returns(answer.Task);

            var opening = this.viewModel.OpenCommand.Execute().ToTask();
            this.viewModel.Dispose();
            answer.SetResult(new OrganizationSettings(false));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(async () => await opening, Throws.Nothing);
                Assert.That(this.viewModel.IsOpen, Is.False);
                Assert.That(this.viewModel.IsBranchingEnabled, Is.True);
            }
        }
    }
}
