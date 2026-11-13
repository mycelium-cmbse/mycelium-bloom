// ------------------------------------------------------------------------------------------------
// <copyright file="HomeViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Home
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;

    using DynamicData;

    using ErrorOr;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Time.Testing;

    using Moq;

    using Mycelium.Bloom.ViewModel.Home;
    using Mycelium.SDK.REST;

    using SysML2.NET.PSM;

    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class HomeViewModelTestFixture
    {
        private static readonly string[] ExpectedNamesWhenConnected = ["Spacecraft Mission", "GroundStation-v2", "Lunar Lander"];

        private static readonly string[] ExpectedNamesWhenDisconnected = ["Lunar Lander"];

        private Mock<ISessionService> sessionService;

        private Mock<ILogger<HomeViewModel>> logger;

        private FakeTimeProvider timeProvider;

        private Project[] projects;

        private SynchronizationContext testContext;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 11, 13, 9, 0, 0, TimeSpan.Zero));
            var created = this.timeProvider.GetUtcNow().UtcDateTime.AddDays(-2);
            this.projects = [new Project { Id = Guid.NewGuid(), Name = "Spacecraft Mission", Description = "A model", Created = created }, new Project { Id = Guid.NewGuid(), Name = "GroundStation-v2", Created = created }];
            this.sessionService = new Mock<ISessionService>(MockBehavior.Strict);
            this.sessionService.Setup(service => service.GetProjectsAsync(It.IsAny<QueryParameters>(), It.IsAny<CancellationToken>())).ReturnsAsync(ErrorOrFactory.From<IReadOnlyList<Project>>(this.projects));
            this.logger = new Mock<ILogger<HomeViewModel>>();
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyThePageReadsTheProjectsOfTheServerOnlyWhenAConnectionIsOpen(bool isConnected)
        {
            this.sessionService.SetupGet(service => service.ServerAddress).Returns(isConnected ? new Uri("https://fabric.example.org") : null);

            using var viewModel = new HomeViewModel(this.sessionService.Object, this.timeProvider, this.logger.Object);
            viewModel.Projects.Add(new HomeProjectRowViewModel(new Project { Id = Guid.NewGuid(), Name = "Lunar Lander" }, this.timeProvider.GetUtcNow()));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsConnected, Is.EqualTo(isConnected));
                Assert.That(viewModel.IsBusy, Is.EqualTo(!isConnected));
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(viewModel.Rows.Select(row => row.Name), Is.EqualTo(isConnected ? ExpectedNamesWhenConnected : ExpectedNamesWhenDisconnected));
                Assert.That(viewModel.Rows.SkipLast(1).Select(row => row.CreatedText), Has.All.EqualTo("2 days ago"));
                this.sessionService.Verify(service => service.GetProjectsAsync(It.IsAny<QueryParameters>(), It.IsAny<CancellationToken>()), isConnected ? Times.Once() : Times.Never());
            }
        }
    }
}
