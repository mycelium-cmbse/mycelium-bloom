// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Workspace
{
    using System;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.SDK.REST;

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class WorkspaceProjectViewModelTestFixture
    {
        private Mock<ISessionService> sessionService;

        private Mock<IOrganizationContextService> organizationService;

        private Mock<ILogger<WorkspaceProjectViewModel>> logger;

        private Project project;

        private Organization organization;

        private WorkspaceProjectViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.project = new Project { Id = Guid.NewGuid(), Name = "Spacecraft Mission" };
            this.organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            this.sessionService = new Mock<ISessionService>(MockBehavior.Strict);
            this.sessionService.SetupGet(service => service.ServerAddress).Returns(new Uri("https://fabric.example.org"));
            this.sessionService.Setup(service => service.GetProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(SessionErrors.ProjectNotFound());
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.project);
            this.organizationService = new Mock<IOrganizationContextService>(MockBehavior.Strict);
            this.organizationService.Setup(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "The organization does not exist."));
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationContext(null, this.organization, null));
            this.logger = new Mock<ILogger<WorkspaceProjectViewModel>>();
            this.logger.Setup(logger => logger.IsEnabled(LogLevel.Error)).Returns(true);
            this.viewModel = new WorkspaceProjectViewModel(this.sessionService.Object, this.organizationService.Object, this.logger.Object);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [TestCase("orbital-systems", true, 1)]
        [TestCase("unknown-organization", false, 1)]
        [TestCase("", false, 0)]
        [TestCase(" ", false, 0)]
        public async Task VerifyTheProjectIsOpenedWithTheOrganizationItWasOpenedFrom(string organizationSlug, bool hasOrganization, int organizationReads)
        {
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), organizationSlug)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                this.organizationService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(organizationReads));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.SameAs(hasOrganization ? this.organization : null));
                Assert.That(this.viewModel.OrganizationPath, Is.EqualTo(hasOrganization ? "organizations/orbital-systems" : null));
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [TestCase(null, false)]
        [TestCase("not-a-project", true)]
        [TestCase("6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01", true)]
        public async Task VerifyAnAddressWithoutAKnownProjectOpensNothing(string projectValue, bool isNotFound)
        {
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(projectValue, "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.IsNotFound, Is.EqualTo(isNotFound));
                Assert.That(this.viewModel.LeavePath, Is.Null);
                this.organizationService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyTheStartPageKeepsTheProjectAndOrganizationWhenNoConnectionIsOpen()
        {
            this.sessionService.SetupGet(service => service.ServerAddress).Returns((Uri)null);

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.LeavePath, Is.EqualTo($"/?returnProject={this.project.Id}&returnOrganization=orbital-systems"));
                Assert.That(this.viewModel.Project, Is.Null);
            }
        }

        [TestCase(false, false, "Error")]
        [TestCase(true, true, null)]
        public async Task VerifyAServerThatCannotBeReachedLeavesForTheErrorPageAndARefusedProjectIsNotFound(bool refused, bool isNotFound, string leavePath)
        {
            var error = refused ? Error.Forbidden(ErrorCodes.Forbidden, "Refused.") : SessionErrors.Unavailable();
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(error);

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(1));
                Assert.That(this.viewModel.IsNotFound, Is.EqualTo(isNotFound));
                Assert.That(this.viewModel.LeavePath, Is.EqualTo(leavePath));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyALaterOpeningReplacesTheFirstAndIsStoppedByCloseOrDisposal(bool disposes)
        {
            var other = new Project { Id = Guid.NewGuid(), Name = "Lunar Lander" };
            var firstAnswer = new TaskCompletionSource<ErrorOr<Project>>();
            var secondAnswer = new TaskCompletionSource<ErrorOr<Project>>();
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).Returns(firstAnswer.Task);
            this.sessionService.Setup(service => service.GetProjectAsync(other.Id, It.IsAny<CancellationToken>())).Returns(secondAnswer.Task);

            var first = this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();
            var second = this.viewModel.Open.Execute(new WorkspaceProjectAddress(other.Id.ToString(), null)).ToTask();
            firstAnswer.SetResult(this.project);
            await first;

            if (disposes)
            {
                this.viewModel.Dispose();
            }
            else
            {
                this.viewModel.Close();
            }

            secondAnswer.SetResult(other);
            await second;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [Test]
        public async Task VerifyAPageRemovedWhileTheServerAnswersLeavesNothingBehind()
        {
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(() =>
            {
                this.viewModel.Close();
                return new OrganizationContext(null, this.organization, null);
            });

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [Test]
        public async Task VerifyAnUnexpectedFailureLeavesForTheErrorPageAndCloseForgetsIt()
        {
            var failure = new InvalidOperationException();
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ThrowsAsync(failure);

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                this.logger.Verify(logger => logger.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), failure, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
                Assert.That(this.viewModel.Errors[0].Code, Is.EqualTo(ErrorCodes.Unavailable));
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.LeavePath, Is.EqualTo("Error"));
            }

            this.viewModel.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }
    }
}
