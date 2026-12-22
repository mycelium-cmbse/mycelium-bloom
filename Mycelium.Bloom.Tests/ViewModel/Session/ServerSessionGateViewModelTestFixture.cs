// ------------------------------------------------------------------------------------------------
// <copyright file="ServerSessionGateViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Session
{
    using System;
    using System.Collections.Generic;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.ViewModel.Session;
    using Mycelium.SDK.REST;

    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class ServerSessionGateViewModelTestFixture
    {
        private const string FabricSegment = "aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv";

        private Mock<ISessionService> sessionService;

        private SynchronizationContext testContext;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.sessionService = new Mock<ISessionService>(MockBehavior.Strict);
            this.sessionService.SetupGet(service => service.ServerAddress).Returns((Uri)null);
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [TestCase("", null, true, null)]
        [TestCase("account", null, true, null)]
        [TestCase(FabricSegment, null, false, "fabric.example.org")]
        [TestCase(FabricSegment, "https://fabric.example.org/", true, "fabric.example.org")]
        [TestCase(FabricSegment, "http://localhost:5000/", false, "fabric.example.org")]
        public async Task VerifyThePagesShowWhenTheAddressNamesNoServerOrTheOpenOne(string segment, string openAddress, bool showsPages, string serverName)
        {
            this.sessionService.SetupGet(service => service.ServerAddress).Returns(openAddress is null ? null : new Uri(openAddress));
            using var viewModel = new ServerSessionGateViewModel(this.sessionService.Object) { BaseSegment = segment };

            var opened = viewModel.ShowsPages && await viewModel.Open.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.ShowsPages, Is.EqualTo(showsPages));
                Assert.That(viewModel.ServerName, Is.EqualTo(serverName));
                Assert.That(opened, Is.EqualTo(showsPages));
            }
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public async Task VerifyOpeningTheServerOfTheAddressShowsThePagesOnlyWhenItAnswers(bool fails, bool showsPages)
        {
            ErrorOr<IReadOnlyList<Project>> answer = fails ? SessionErrors.Unavailable() : Array.Empty<Project>();
            this.sessionService.Setup(service => service.OpenAsync(new Uri("https://fabric.example.org/"), It.IsAny<CancellationToken>())).ReturnsAsync(answer);
            using var viewModel = new ServerSessionGateViewModel(this.sessionService.Object) { BaseSegment = FabricSegment };

            var opened = await viewModel.Open.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(opened, Is.EqualTo(showsPages));
                Assert.That(viewModel.ShowsPages, Is.EqualTo(showsPages));
                this.sessionService.Verify(service => service.OpenAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public void VerifyAnUnexpectedFailureKeepsThePagesHidden()
        {
            this.sessionService.Setup(service => service.OpenAsync(It.IsAny<Uri>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException());
            using var viewModel = new ServerSessionGateViewModel(this.sessionService.Object) { BaseSegment = FabricSegment };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(async () => await viewModel.Open.Execute().ToTask(), Throws.InvalidOperationException);
                Assert.That(viewModel.ShowsPages, Is.False);
            }
        }
    }
}
