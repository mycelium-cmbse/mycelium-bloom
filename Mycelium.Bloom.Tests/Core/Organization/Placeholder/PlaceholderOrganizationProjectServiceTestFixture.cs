// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationProjectServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Organization.Placeholder
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Options;
    using Microsoft.Extensions.Time.Testing;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.Organization.Placeholder;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK;

    [TestFixture]
    public sealed class PlaceholderOrganizationProjectServiceTestFixture
    {
        private static readonly string[] UsingProjects = ["Aurora Orbiter", "Ocean Survey"];

        private FakeTimeProvider timeProvider;

        private MockedDataService mockedData;

        private Guid orbitalSystemsId;

        private OrganizationOptions options;

        private PlaceholderOrganizationProjectService service;

        [SetUp]
        public void SetUp()
        {
            this.timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero));
            this.mockedData = new MockedDataService(this.timeProvider);
            this.orbitalSystemsId = this.mockedData.Organizations["orbital-systems"].Id;
            this.options = new OrganizationOptions();
            this.service = new PlaceholderOrganizationProjectService(this.mockedData, this.timeProvider, Options.Create(this.options));
        }

        [Test]
        public async Task VerifyProjectsAreTheMockedProjectsOfTheOrganization()
        {
            var projects = await this.service.GetProjectsAsync(this.orbitalSystemsId, CancellationToken.None);
            var unknown = await this.service.GetProjectsAsync(Guid.NewGuid(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projects.Value, Has.Count.EqualTo(12));
                Assert.That(projects.Value.Select(project => project.Involves.Count), Has.Member(12));
                Assert.That(unknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
                Assert.That(unknown.FirstError.Code, Is.EqualTo(ErrorCodes.NotFound));
            }
        }

        [Test]
        public async Task VerifyACreatedProjectIsEchoed()
        {
            var created = await this.service.CreateProjectAsync(this.orbitalSystemsId, new NewProjectRequest("Europa Probe", "Icy moon study", ProjectMode.Concurrent, true, "main"), CancellationToken.None);
            var unknown = await this.service.CreateProjectAsync(Guid.NewGuid(), new NewProjectRequest("Europa Probe", string.Empty, ProjectMode.Regular, true, "main"), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(created.Value.Name, Is.EqualTo("Europa Probe"));
                Assert.That(created.Value.CurrentMode, Is.EqualTo(ProjectMode.Concurrent));
                Assert.That(created.Value.Visibility, Is.EqualTo(ProjectVisibility.Private));
                Assert.That(created.Value.Involves.Single().Role, Is.EqualTo(ProjectMemberRole.Administrator));
                Assert.That(unknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
            }
        }

        [Test]
        public async Task VerifyOnlyTheProjectsTheAccountAdministersAreOpenToChanges()
        {
            var access = await this.service.GetProjectAccessAsync(this.orbitalSystemsId, CancellationToken.None);
            var unknown = await this.service.GetProjectAccessAsync(Guid.NewGuid(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(access.Value, Has.Count.EqualTo(12));
                Assert.That(access.Value.Count(entry => entry.CanChangeLifecycle), Is.EqualTo(4));
                Assert.That(access.Value.All(entry => entry.CanDelete), Is.True);
                Assert.That(unknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
            }
        }

        [TestCase("Aurora Orbiter", null)]
        [TestCase(null, ErrorType.NotFound)]
        public async Task VerifyALifecycleChangeIsEchoedOrNotFound(string name, ErrorType? expectedType)
        {
            var project = this.mockedData.Organizations["orbital-systems"].Projects.FirstOrDefault(candidate => candidate.Name == name);
            var projectId = project?.Id ?? Guid.NewGuid();

            var result = await this.service.ChangeLifecycleAsync(projectId, ProjectLifecycleKind.Archived, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError ? result.FirstError.Type : (ErrorType?)null, Is.EqualTo(expectedType));

                if (!result.IsError)
                {
                    Assert.That(result.Value.Id, Is.EqualTo(projectId));
                    Assert.That(result.Value.Lifecycle, Is.EqualTo(ProjectLifecycleKind.Archived));
                    Assert.That(result.Value.UpdatedOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime));
                    Assert.That(project.Lifecycle, Is.EqualTo(ProjectLifecycleKind.Open));
                }
            }
        }

        [TestCase(ProjectDeletionPolicy.Unrestricted, false)]
        [TestCase(ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, true)]
        [TestCase(ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, true)]
        public async Task VerifyTheImpactNamesTheUsingProjectsThePolicyAndItsVerdict(ProjectDeletionPolicy policy, bool usedIsBlocked)
        {
            var projects = this.mockedData.Organizations["orbital-systems"].Projects;
            this.options.PlaceholderDeletionPolicy = policy;

            var used = await this.service.GetProjectDeletionImpactAsync(projects.Single(project => project.Name == "Thermal Reference Models").Id, CancellationToken.None);
            var unused = await this.service.GetProjectDeletionImpactAsync(projects.Single(project => project.Name == "Aurora Orbiter").Id, CancellationToken.None);
            var unknown = await this.service.GetProjectDeletionImpactAsync(Guid.NewGuid(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(used.Value.UsingProjects, Is.EqualTo(UsingProjects));
                Assert.That(used.Value.Policy, Is.EqualTo(policy));
                Assert.That(used.Value.IsBlocked, Is.EqualTo(usedIsBlocked));
                Assert.That(used.Value.MemberCount, Is.EqualTo(4));
                Assert.That(unused.Value.UsingProjects, Is.Empty);
                Assert.That(unused.Value.IsBlocked, Is.False);
                Assert.That(unknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
            }
        }

        [TestCase("Thermal Reference Models", null)]
        [TestCase(null, ErrorType.NotFound)]
        public async Task VerifyADeletionIsEchoedOrNotFound(string name, ErrorType? expectedType)
        {
            var projectId = this.mockedData.Organizations["orbital-systems"].Projects.FirstOrDefault(project => project.Name == name)?.Id ?? Guid.NewGuid();

            var result = await this.service.DeleteProjectAsync(projectId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError ? result.FirstError.Type : (ErrorType?)null, Is.EqualTo(expectedType));
                Assert.That(result.IsError ? Guid.Empty : result.Value, Is.EqualTo(result.IsError ? Guid.Empty : projectId));
            }
        }

        [Test]
        public void VerifyACancelledRequestIsNotAnswered()
        {
            Assert.That(() => this.service.GetProjectsAsync(this.orbitalSystemsId, new CancellationToken(true)), Throws.InstanceOf<OperationCanceledException>());
        }
    }
}
