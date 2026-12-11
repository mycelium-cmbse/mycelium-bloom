// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceContextServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Context
{
    using System;

    using Moq;

    using Mycelium.Bloom.Core.Context;

    using SySML2.NET.REST;

    [TestFixture]
    public sealed class WorkspaceContextServiceTestFixture
    {
        [Test]
        public void VerifyActivateBranchReplacesTheWholeTargetAndClearReleasesIt()
        {
            var session = new Mock<ISessionContext>(MockBehavior.Strict);
            session.SetupGet(x => x.Client).Returns(Mock.Of<IPsmApiClient>());
            var service = new WorkspaceContextService(session.Object);
            Assert.That(service.ActiveBranch, Is.Null);
            var project = Guid.NewGuid();
            var branch = Guid.NewGuid();

            service.ActivateBranch(project, branch);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.ActiveBranch.ProjectId, Is.EqualTo(project));
                Assert.That(service.ActiveBranch.BranchId, Is.EqualTo(branch));
            }
            var replacement = Guid.NewGuid();
            service.ActivateBranch(project, replacement);
            Assert.That(service.ActiveBranch.BranchId, Is.EqualTo(replacement));
            service.Clear();
            service.Clear();
            Assert.That(service.ActiveBranch, Is.Null);
            session.VerifyGet(x => x.Client, Times.AtLeastOnce);
            session.VerifyNoOtherCalls();
        }

        [Test]
        public void VerifyActiveBranchIsUnavailableAfterDisconnectOrReconnect()
        {
            var session = new Mock<ISessionContext>(MockBehavior.Strict);
            session.SetupGet(x => x.Client).Returns(Mock.Of<IPsmApiClient>());
            var service = new WorkspaceContextService(session.Object);
            service.ActivateBranch(Guid.NewGuid(), Guid.NewGuid());
            Assert.That(service.ActiveBranch, Is.Not.Null);

            session.SetupGet(x => x.Client).Returns((IPsmApiClient)null);
            Assert.That(service.ActiveBranch, Is.Null);

            session.SetupGet(x => x.Client).Returns(Mock.Of<IPsmApiClient>());
            Assert.That(service.ActiveBranch, Is.Null);

            service.ActivateBranch(Guid.NewGuid(), Guid.NewGuid());
            Assert.That(service.ActiveBranch, Is.Not.Null);
        }

        [Test]
        public void VerifyActivateBranchRequiresConnectionAndNonemptyIdentities()
        {
            var session = new Mock<ISessionContext>(MockBehavior.Strict);
            session.SetupGet(x => x.Client).Returns((IPsmApiClient)null);
            var service = new WorkspaceContextService(session.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => service.ActivateBranch(Guid.Empty, Guid.NewGuid()), Throws.ArgumentException);
                Assert.That(() => service.ActivateBranch(Guid.NewGuid(), Guid.Empty), Throws.ArgumentException);
                Assert.That(() => service.ActivateBranch(Guid.NewGuid(), Guid.NewGuid()), Throws.InvalidOperationException);
                Assert.That(service.ActiveBranch, Is.Null);
                Assert.That(() => new WorkspaceContextService(null), Throws.ArgumentNullException);
            }
        }
    }
}
