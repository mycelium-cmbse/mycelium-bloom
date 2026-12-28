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
    using Microsoft.Extensions.Logging.Testing;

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

        private FakeLogger<WorkspaceProjectViewModel> logger;

        private Project project;

        private Organization organization;

        private WorkspaceProjectViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.project = new Project { Id = Guid.Parse("c6c37643-e6fc-4ed1-82fb-31ab57715af3"), Name = "Spacecraft Mission" };
            this.organization = new Organization { Id = Guid.Parse("5cb35abb-552d-427f-8870-e5feb183c7f7"), Name = "Orbital Systems" };
            this.sessionService = new Mock<ISessionService>(MockBehavior.Strict);
            this.sessionService.SetupGet(service => service.ServerAddress).Returns(new Uri("https://fabric.example.org"));
            this.sessionService.Setup(service => service.GetProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(SessionErrors.ProjectNotFound());
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.project);
            this.organizationService = new Mock<IOrganizationContextService>(MockBehavior.Strict);
            this.organizationService.Setup(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "The organization does not exist."));
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationContext(null, this.organization, null));
            this.logger = new FakeLogger<WorkspaceProjectViewModel>();
            this.viewModel = new WorkspaceProjectViewModel(this.sessionService.Object, this.organizationService.Object, this.logger);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [Test]
        public async Task VerifyEqualAddressesReuseThePendingAndCompletedOpeningUntilClose()
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            var pending = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = CancellationToken.None;
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()))
                .Returns((Guid _, CancellationToken cancellation) =>
                {
                    token = cancellation;
                    return pending.Task;
                });

            var first = this.viewModel.Open.Execute(address).ToTask();
            var repeated = this.viewModel.Open.Execute(address with { }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(token.IsCancellationRequested, Is.False);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Once);
            }

            pending.SetResult(this.project);
            await Task.WhenAll(first, repeated);
            await this.viewModel.Open.Execute(address with { }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.SameAs(this.organization));
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Once);
                this.organizationService.Verify(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>()), Times.Once);
            }

            this.viewModel.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
            }

            await this.viewModel.Open.Execute(address).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [Test]
        public async Task VerifyChangingOnlyTheOrganizationReopensTheProjectAndRemovingTheProjectClearsIt()
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            await this.viewModel.Open.Execute(address).ToTask();
            Assert.That(this.viewModel.Organization, Is.SameAs(this.organization));

            await this.viewModel.Open.Execute(address with { Organization = null }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(null, null)).ToTask();
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(null, null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
                this.sessionService.Verify(service => service.GetProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyReturningToTheFirstAddressRejectsBothSupersededResponses(bool throws)
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), null);
            var other = Guid.Parse("245110a5-7999-4836-ad9b-253b4c6ff6ce");
            var original = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var intermediate = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.sessionService.SetupSequence(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).Returns(original.Task).ReturnsAsync(this.project);
            this.sessionService.Setup(service => service.GetProjectAsync(other, It.IsAny<CancellationToken>())).Returns(intermediate.Task);

            var first = this.viewModel.Open.Execute(address).ToTask();
            var second = this.viewModel.Open.Execute(new WorkspaceProjectAddress(other.ToString(), null)).ToTask();
            await this.viewModel.Open.Execute(address with { }).ToTask();
            Assert.That(this.viewModel.Project, Is.SameAs(this.project));

            if (throws)
            {
                intermediate.SetException(new InvalidOperationException());
            }
            else
            {
                intermediate.SetResult(SessionErrors.Unavailable());
            }

            await second;
            original.SetResult(new Project { Id = this.project.Id, Name = "Earlier reading" });
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
                Assert.That(this.logger.Collector.Count, Is.Zero);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.Is<CancellationToken>(token => token.IsCancellationRequested)), Times.Once);
                this.sessionService.Verify(service => service.GetProjectAsync(other, It.Is<CancellationToken>(token => token.IsCancellationRequested)), Times.Once);
            }
        }

        [Test]
        public async Task VerifyClosingWhenTheOrganizationIsPublishedClearsTheWholeOpening()
        {
            var observed = false;
            this.viewModel.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(WorkspaceProjectViewModel.Organization) && this.viewModel.Organization is not null)
                {
                    observed = true;
                    this.viewModel.Close();
                }
            };

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(observed, Is.True);
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
            }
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
        public async Task VerifyClosingWhileTheOrganizationIsReadLeavesNothingBehind()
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

            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            await this.viewModel.Open.Execute(address).ToTask();
            await this.viewModel.Open.Execute(address with { }).ToTask();

            Assert.That(this.logger.Collector.Count, Is.EqualTo(1));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.logger.LatestRecord.Level, Is.EqualTo(LogLevel.Error));
                Assert.That(this.logger.LatestRecord.Exception, Is.SameAs(failure));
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
