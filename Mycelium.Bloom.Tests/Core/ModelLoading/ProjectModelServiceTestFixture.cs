// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectModelServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.ModelLoading
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;
    using Microsoft.Extensions.Time.Testing;

    using Moq;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.ModelLoading;

    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Dal;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using DtoNamespace = SysML2.NET.Core.DTO.Root.Namespaces.Namespace;
    using DtoOwningMembership = SysML2.NET.Core.DTO.Root.Namespaces.OwningMembership;
    using DtoPartDefinition = SysML2.NET.Core.DTO.Systems.Parts.PartDefinition;

    /// <summary>
    /// Tests the <see cref="ProjectModelService" />: reading a server project and following its commits.
    /// </summary>
    [TestFixture]
    public sealed class ProjectModelServiceTestFixture
    {
        private static readonly Guid RootId = Guid.Parse("0193b8a2-5f4e-4c1d-9a3b-2e6f8d4c1a71");

        private static readonly Guid BatteryMembershipId = Guid.Parse("0193b8a2-5f4e-4c1d-9a3b-2e6f8d4c1a72");

        private static readonly Guid BatteryId = Guid.Parse("0193b8a2-5f4e-4c1d-9a3b-2e6f8d4c1a73");

        private static readonly Guid PanelMembershipId = Guid.Parse("0193b8a2-5f4e-4c1d-9a3b-2e6f8d4c1a74");

        private static readonly Guid PanelId = Guid.Parse("0193b8a2-5f4e-4c1d-9a3b-2e6f8d4c1a75");

        private static readonly Guid FirstHead = Guid.Parse("0193b8a3-0c7d-7e45-9f26-1d8b4a6e2c91");

        private static readonly Guid SecondHead = Guid.Parse("0193b8a3-0c7d-7e45-9f26-1d8b4a6e2c92");

        private Mock<IServerProjectReader> reader;

        private Assembler assembler;

        private FakeTimeProvider timeProvider;

        private Mock<ILogger<ProjectModelService>> logger;

        private ProjectModelService service;

        [SetUp]
        public void SetUp()
        {
            this.reader = new Mock<IServerProjectReader>();
            this.reader.Setup(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(FirstHead);
            this.reader.Setup(reader => reader.ReadElementsAsync(FirstHead, It.IsAny<CancellationToken>())).ReturnsAsync(CreateProject("battery", withPanel: true));
            this.reader.Setup(reader => reader.ReadElementsAsync(SecondHead, It.IsAny<CancellationToken>())).ReturnsAsync(CreateProject("spareBattery", withPanel: false));

            this.assembler = new Assembler(NullLoggerFactory.Instance);
            this.timeProvider = new FakeTimeProvider();
            this.logger = new Mock<ILogger<ProjectModelService>>();
            this.service = this.CreateService(new ServerModelOptions { Server = new Uri("https://models.example.com/"), Project = Guid.Parse("0193b8a2-5f4e-7c1d-9a3b-2e6f8d4c1a70") });
        }

        [TearDown]
        public void TearDown()
        {
            this.service.Dispose();
        }

        [Test]
        public async Task VerifyLoad()
        {
            using var sampleOnly = this.CreateService(new ServerModelOptions());

            var root = await this.service.LoadAsync(CancellationToken.None);
            var rootAgain = await this.service.LoadAsync(CancellationToken.None);
            var battery = this.assembler.Cache[BatteryId].Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sampleOnly.IsServerProject, Is.False);
                Assert.That(sampleOnly.ProjectId, Is.EqualTo(Guid.Empty));
                Assert.That(() => sampleOnly.LoadAsync(CancellationToken.None), Throws.InvalidOperationException);
                Assert.That(this.service.IsServerProject, Is.True);
                Assert.That(root.Id, Is.EqualTo(RootId));
                Assert.That(rootAgain, Is.SameAs(root));
                Assert.That(root.ownedMember, Has.Count.EqualTo(2));
                Assert.That(this.service.Contains(battery), Is.True);
                this.reader.Verify(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>()), Times.Once);
                this.reader.Verify(reader => reader.ReadElementsAsync(FirstHead, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyRefresh()
        {
            var changes = new List<INamespace>();
            using var subscription = this.service.ModelChanged.Subscribe(changes.Add);

            var beforeLoad = await this.service.RefreshAsync(CancellationToken.None);
            var root = await this.service.LoadAsync(CancellationToken.None);
            var battery = this.assembler.Cache[BatteryId].Value;
            var panel = this.assembler.Cache[PanelId].Value;
            var sameHead = await this.service.RefreshAsync(CancellationToken.None);

            this.reader.Setup(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(SecondHead);
            var newHead = await this.service.RefreshAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(beforeLoad, Is.False);
                Assert.That(sameHead, Is.False);
                Assert.That(newHead, Is.True);
                Assert.That(changes, Is.EqualTo(new[] { root }));
                Assert.That(this.assembler.Cache[BatteryId].Value, Is.SameAs(battery));
                Assert.That(battery.DeclaredName, Is.EqualTo("spareBattery"));
                Assert.That(this.assembler.Cache.ContainsKey(PanelId), Is.False);
                Assert.That(this.service.Contains(panel), Is.False);
                Assert.That(root.ownedMember, Has.Count.EqualTo(1));
                this.reader.Verify(reader => reader.ReadElementsAsync(FirstHead, It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyRefreshWhenTheServerCannotBeRead()
        {
            var changes = new List<INamespace>();
            using var subscription = this.service.ModelChanged.Subscribe(changes.Add);
            await this.service.LoadAsync(CancellationToken.None);

            this.reader.Setup(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("The server is down."));
            var whileDown = await this.service.RefreshAsync(CancellationToken.None);

            this.reader.Setup(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(SecondHead);
            var whenBack = await this.service.RefreshAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileDown, Is.False);
                Assert.That(whenBack, Is.True);
                Assert.That(changes, Has.Count.EqualTo(1));
                this.logger.Verify(logger => logger.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<HttpRequestException>(), It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyPeriodicCheck()
        {
            var page = new RecordingSynchronizationContext();
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(page);
            using var onPage = this.CreateService(new ServerModelOptions { Server = new Uri("https://models.example.com/"), Project = Guid.Parse("0193b8a2-5f4e-7c1d-9a3b-2e6f8d4c1a70") });
            SynchronizationContext.SetSynchronizationContext(previous);

            var changes = new List<INamespace>();
            using var subscription = onPage.ModelChanged.Subscribe(changes.Add);
            await onPage.LoadAsync(CancellationToken.None);
            this.reader.Setup(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>())).ReturnsAsync(SecondHead);

            this.timeProvider.Advance(TimeSpan.FromSeconds(14));
            var postedBeforeInterval = page.Count;
            this.timeProvider.Advance(TimeSpan.FromSeconds(1));
            var changesBeforePageRuns = changes.Count;
            page.RunAll();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(postedBeforeInterval, Is.Zero);
                Assert.That(changesBeforePageRuns, Is.Zero, "The check runs on the page, not on the timer.");
                Assert.That(changes, Has.Count.EqualTo(1));
            }

            onPage.Dispose();
            this.timeProvider.Advance(TimeSpan.FromSeconds(15));
            page.RunAll();

            this.reader.Verify(reader => reader.ReadHeadAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        private ProjectModelService CreateService(ServerModelOptions options)
        {
            return new ProjectModelService(Options.Create(options), this.reader.Object, this.assembler, this.timeProvider, this.logger.Object);
        }

        /// <summary>
        /// Creates a project with a root namespace, a battery and, optionally, a solar panel.
        /// </summary>
        private static List<DtoElement> CreateProject(string batteryName, bool withPanel)
        {
            var root = new DtoNamespace { Id = RootId, OwnedRelationship = [BatteryMembershipId] };
            var batteryMembership = new DtoOwningMembership { Id = BatteryMembershipId, OwningRelatedElement = RootId, OwnedRelatedElement = [BatteryId] };
            var battery = new DtoPartDefinition { Id = BatteryId, DeclaredName = batteryName, OwningRelationship = BatteryMembershipId };
            List<DtoElement> elements = [root, batteryMembership, battery];

            if (withPanel)
            {
                root.OwnedRelationship.Add(PanelMembershipId);
                elements.Add(new DtoOwningMembership { Id = PanelMembershipId, OwningRelatedElement = RootId, OwnedRelatedElement = [PanelId] });
                elements.Add(new DtoPartDefinition { Id = PanelId, DeclaredName = "solarPanel", OwningRelationship = PanelMembershipId });
            }

            return elements;
        }

        /// <summary>
        /// Stands for the renderer of a page: keeps the posted work until the test runs it.
        /// </summary>
        private sealed class RecordingSynchronizationContext : SynchronizationContext
        {
            private readonly Queue<(SendOrPostCallback Callback, object State)> posted = new();

            public int Count => this.posted.Count;

            public override void Post(SendOrPostCallback d, object state)
            {
                this.posted.Enqueue((d, state));
            }

            public void RunAll()
            {
                while (this.posted.TryDequeue(out var work))
                {
                    work.Callback(work.State);
                }
            }
        }
    }
}
