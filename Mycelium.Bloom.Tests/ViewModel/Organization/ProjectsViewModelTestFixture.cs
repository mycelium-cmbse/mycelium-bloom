// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectsViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Subjects;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using DynamicData;

    using ErrorOr;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Time.Testing;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;
    using RxVoid = ReactiveUI.Primitives.RxVoid;

    [TestFixture]
    public sealed class ProjectsViewModelTestFixture
    {
        private static readonly string[] ExpectedNames = ["Newer", "Older"];

        private static readonly string[] RemainingNames = ["Aurora Orbiter"];

        private DateTimeOffset now;

        private Organization organization;

        private Mock<IOrganizationContextViewModel> context;

        private Mock<IOrganizationProjectService> projectService;

        private FakeTimeProvider timeProvider;

        private Mock<ILogger<ProjectsViewModel>> logger;

        private SynchronizationContext testContext;

        private Mock<INewProjectDialogViewModel> newProject;

        private Subject<FunctionalProject> created;

        private Mock<IArchiveProjectDialogViewModel> archiveProject;

        private Subject<FunctionalProject> archived;

        private Mock<IDeleteProjectDialogViewModel> deleteProject;

        private Subject<Guid> deleted;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.context = new Mock<IOrganizationContextViewModel>();
            this.context.SetupGet(model => model.Organization).Returns(this.organization);
            this.context.SetupGet(model => model.Location).Returns(OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Projects));
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, true));
            this.projectService = new Mock<IOrganizationProjectService>(MockBehavior.Strict);
            this.timeProvider = new FakeTimeProvider(this.now);
            this.logger = new Mock<ILogger<ProjectsViewModel>>();
            this.created = new Subject<FunctionalProject>();
            this.newProject = new Mock<INewProjectDialogViewModel>();
            this.newProject.SetupGet(model => model.Results).Returns(this.created);
            this.archived = new Subject<FunctionalProject>();
            this.archiveProject = new Mock<IArchiveProjectDialogViewModel>();
            this.archiveProject.SetupGet(model => model.Results).Returns(this.archived);
            this.deleted = new Subject<Guid>();
            this.deleteProject = new Mock<IDeleteProjectDialogViewModel>();
            this.deleteProject.SetupGet(model => model.Results).Returns(this.deleted);
        }

        [TearDown]
        public void TearDown()
        {
            this.created.Dispose();
            this.archived.Dispose();
            this.deleted.Dispose();
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [Test]
        public void VerifyProjectsAreLoadedNewestFirst()
        {
            var newer = this.CreateProject("Newer", hoursAgo: 2);
            this.SetUpProjects([this.CreateProject("Older", hoursAgo: 5), newer]);

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.CanCreateProject, Is.True);
                Assert.That(viewModel.Projects.Count, Is.EqualTo(2));
                Assert.That(viewModel.Rows.Select(row => row.Name), Is.EqualTo(ExpectedNames));
                Assert.That(viewModel.Rows[0].Visibility, Is.EqualTo(ProjectVisibility.Private));
                Assert.That(viewModel.Rows[0].Mode, Is.EqualTo(ProjectMode.Regular));
                Assert.That(viewModel.Rows[0].MemberCount, Is.EqualTo(4));
                Assert.That(viewModel.Rows[0].Lifecycle, Is.EqualTo(ProjectLifecycleKind.Open));
                Assert.That(viewModel.Rows[0].UpdatedText, Is.EqualTo("2 hours ago"));
                Assert.That(viewModel.Rows[0].WorkspacePath, Is.EqualTo($"workspace/modeling?project={newer.EngineeringProjectId}&organization=orbital-systems"));
            }
        }

        [TestCase(true, true, ProjectLifecycleKind.Open, true, true, "Open project|Archive…|Delete…")]
        [TestCase(true, false, ProjectLifecycleKind.Archived, false, false, "Open project")]
        [TestCase(false, true, ProjectLifecycleKind.Open, false, true, "Open project|Delete…")]
        public void VerifyTheRowMenuOffersWhatTheAccessAllows(bool canChangeLifecycle, bool canDelete, ProjectLifecycleKind lifecycle, bool canArchive, bool offersDelete, string entries)
        {
            var project = this.CreateProject("Aurora Orbiter", hoursAgo: 1, lifecycle: lifecycle);
            this.SetUpProjects([project], new ProjectAccess(project.Id, canChangeLifecycle, canDelete));

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.Rows[0].CanArchive, Is.EqualTo(canArchive));
                Assert.That(viewModel.Rows[0].CanDelete, Is.EqualTo(offersDelete));
                Assert.That(string.Join('|', viewModel.Rows[0].Actions.Select(action => action.Label)), Is.EqualTo(entries));
            }
        }

        [Test]
        public async Task VerifyOpenProjectAsksTheViewToOpenTheWorkspaceOfTheRow()
        {
            var project = this.CreateProject("Aurora Orbiter", hoursAgo: 1);
            this.SetUpProjects([project], new ProjectAccess(project.Id, true, true));
            using var viewModel = this.CreateViewModel();
            var asked = new List<string>();
            using var handler = viewModel.OpenWorkspace.RegisterHandler(interaction =>
            {
                asked.Add(interaction.Input);
                interaction.SetOutput(RxVoid.Default);
            });

            var row = viewModel.Rows[0];
            await row.Actions[0].Command.Execute(row).ToTask();

            Assert.That(asked, Is.EqualTo(new[] { row.WorkspacePath }));
        }

        [Test]
        public void VerifyAnArchivedProjectReplacesItsRowAndADeletedProjectLeavesTheList()
        {
            var aurora = this.CreateProject("Aurora Orbiter", hoursAgo: 1);
            var lunar = this.CreateProject("Lunar Relay", hoursAgo: 2);
            this.SetUpProjects([aurora, lunar], new ProjectAccess(aurora.Id, true, true), new ProjectAccess(lunar.Id, true, true));

            using var viewModel = this.CreateViewModel();
            this.archived.OnNext(new FunctionalProject { Id = aurora.Id, Name = aurora.Name, Description = aurora.Description, Visibility = aurora.Visibility, CurrentMode = aurora.CurrentMode, Lifecycle = ProjectLifecycleKind.Archived, Involves = aurora.Involves, UpdatedOn = this.now.UtcDateTime });
            var afterArchive = viewModel.Rows.Select(row => (row.Name, row.Lifecycle)).ToArray();
            this.deleted.OnNext(lunar.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterArchive, Is.EqualTo(new[] { ("Aurora Orbiter", ProjectLifecycleKind.Archived), ("Lunar Relay", ProjectLifecycleKind.Open) }));
                Assert.That(viewModel.Rows.Select(row => row.Name), Is.EqualTo(RemainingNames));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyACreatedProjectComesFirstAndTheDialogExistsOnlyWhenTheAccountMayCreate(bool canCreate)
        {
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(true, canCreate));
            this.SetUpProjects([this.CreateProject("Older", hoursAgo: 5)]);

            var viewModel = this.CreateViewModel();
            this.created.OnNext(this.CreateProject("Created", hoursAgo: 0));
            viewModel.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.NewProject, canCreate ? Is.SameAs(this.newProject.Object) : Is.Null);
                Assert.That(viewModel.Rows[0].Name, Is.EqualTo(canCreate ? "Created" : "Older"));
                this.newProject.Verify(model => model.Dispose(), canCreate ? Times.Once() : Times.Never());
                this.archiveProject.Verify(model => model.Dispose(), Times.Once);
                this.deleteProject.Verify(model => model.Dispose(), Times.Once);
            }
        }

        [Test]
        public void VerifyAProjectAddedToTheSourceListJoinsTheRowsWithoutAnotherLoad()
        {
            this.SetUpProjects([this.CreateProject("Aurora Orbiter", hoursAgo: 1)]);

            using var viewModel = this.CreateViewModel();
            var draft = this.CreateProject("Draft", hoursAgo: 0, lifecycle: ProjectLifecycleKind.Preparation);
            viewModel.Projects.Add(new ProjectRowViewModel(draft, new ProjectAccess(draft.Id, false, false), this.now, "orbital-systems"));

            Assert.That(viewModel.Rows, Has.Count.EqualTo(2));
        }

        [Test]
        public void VerifyOrganizationWithoutProjectHasNoRows()
        {
            this.context.SetupGet(model => model.Capabilities).Returns(new OrganizationCapabilities(false, false));
            this.SetUpProjects([]);

            using var viewModel = this.CreateViewModel();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Rows, Is.Empty);
                Assert.That(viewModel.CanCreateProject, Is.False);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyAFailedReadingShowsTheErrorAndIgnoresACreatedProject(bool accessFails)
        {
            var unavailable = Error.Unexpected(ErrorCodes.Unavailable, "Down.");
            this.projectService.Setup(service => service.GetProjectsAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(accessFails ? ErrorOrFactory.From<IReadOnlyList<FunctionalProject>>([this.CreateProject("Older", hoursAgo: 5)]) : unavailable);
            this.projectService.Setup(service => service.GetProjectAccessAsync(this.organization.Id, It.IsAny<CancellationToken>())).ReturnsAsync(accessFails ? unavailable : ErrorOrFactory.From<IReadOnlyList<ProjectAccess>>(Array.Empty<ProjectAccess>()));

            using var viewModel = this.CreateViewModel();
            this.created.OnNext(this.CreateProject("Created", hoursAgo: 0));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.Errors, Has.Count.EqualTo(1));
                Assert.That(viewModel.Rows, Is.Empty);
            }
        }

        private FunctionalProject CreateProject(string name, int hoursAgo, ProjectLifecycleKind lifecycle = ProjectLifecycleKind.Open)
        {
            return new FunctionalProject
            {
                Id = Guid.NewGuid(),
                EngineeringProjectId = Guid.NewGuid(),
                Name = name,
                Description = "Description",
                Visibility = ProjectVisibility.Private,
                CurrentMode = ProjectMode.Regular,
                Lifecycle = lifecycle,
                Involves = [.. Enumerable.Range(0, 4).Select(_ => new ProjectMember { Id = Guid.NewGuid() })],
                UpdatedOn = this.now.UtcDateTime.AddHours(-hoursAgo)
            };
        }

        private void SetUpProjects(FunctionalProject[] projects, params ProjectAccess[] access)
        {
            this.projectService
                .Setup(service => service.GetProjectsAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<FunctionalProject>>(projects));
            this.projectService
                .Setup(service => service.GetProjectAccessAsync(this.organization.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<ProjectAccess>>(access));
        }

        private ProjectsViewModel CreateViewModel()
        {
            return new ProjectsViewModel(this.context.Object, this.projectService.Object, this.timeProvider, this.logger.Object, () => this.newProject.Object, () => this.archiveProject.Object, () => this.deleteProject.Object);
        }
    }
}
