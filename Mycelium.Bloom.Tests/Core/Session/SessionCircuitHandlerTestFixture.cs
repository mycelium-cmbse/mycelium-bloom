// ------------------------------------------------------------------------------------------------
// <copyright file="SessionCircuitHandlerTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Session
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    [TestFixture]
    public sealed class SessionCircuitHandlerTestFixture
    {
        [Test]
        public async Task VerifySessionClosesOnlyWhenTheCircuitEnds()
        {
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            session.Setup(x => x.Close());
            var transactions = new Mock<ITransactionLifetime>(MockBehavior.Strict);
            transactions.Setup(x => x.StopAsync()).Returns(Task.CompletedTask);
            var handler = new SessionCircuitHandler(session.Object, transactions.Object);

            await handler.OnConnectionDownAsync(null, CancellationToken.None);
            session.Verify(x => x.Close(), Times.Never);
            await handler.OnCircuitClosedAsync(null, CancellationToken.None);

            session.Verify(x => x.Close(), Times.Once);
            session.VerifyNoOtherCalls();
            transactions.Verify(x => x.StopAsync(), Times.Once);
        }

        [Test]
        public void VerifyConstructorRequiresSession()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new SessionCircuitHandler(null, Mock.Of<ITransactionLifetime>()), Throws.ArgumentNullException);
                Assert.That(() => new SessionCircuitHandler(Mock.Of<ISessionService>(), null), Throws.ArgumentNullException);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyCircuitClosureWaitsForInFlightTransactionAndRejectsQueuedWork(bool rejected)
        {
            var target = new WorkspaceBranch(Guid.NewGuid(), Guid.NewGuid());
            var workspace = new Mock<IWorkspaceContextService>(MockBehavior.Strict);
            workspace.SetupGet(x => x.ActiveBranch).Returns(target);
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            session.Setup(x => x.Close());
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var changes = new ChangeSet();
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None)).Returns(completion.Task);
            var services = new ServiceCollection();
            services.AddApplicationServices();
            services.AddScoped(_ => workspace.Object);
            services.AddScoped(_ => commits.Object);
            services.AddScoped(_ => session.Object);
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var scope = provider.CreateScope();
            var transactions = scope.ServiceProvider.GetRequiredService<ITransactionService>();
            var handler = scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();
            var first = transactions.SubmitAsync(changes, "First");
            var queued = transactions.SubmitAsync(new ChangeSet(), "Queued");

            var shutdown = handler.OnCircuitClosedAsync(null, new CancellationToken(canceled: true));

            try
            {
                session.Verify(x => x.Close(), Times.Never);
                Assert.That(shutdown.IsCompleted, Is.False);
            }
            finally
            {
                completion.TrySetResult(rejected ? Error.Conflict("Server.Rejected", "Rejected") : new Commit());
            }
            var result = await first;
            await Assert.ThatAsync(async () => await queued, Throws.TypeOf<ObjectDisposedException>());
            await shutdown;

            Assert.That(result.IsError, Is.EqualTo(rejected));
            await Assert.ThatAsync(async () => await transactions.SubmitAsync(new ChangeSet(), "After closure"), Throws.TypeOf<ObjectDisposedException>());
            session.Verify(x => x.Close(), Times.Once);
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
            commits.VerifyNoOtherCalls();
        }
    }
}
