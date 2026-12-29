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
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.SDK.REST;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Dal;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;
    using DtoNamespace = SysML2.NET.Core.DTO.Root.Namespaces.Namespace;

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
            using (Assert.EnterMultipleScope())
            {
                session.Verify(x => x.Close(), Times.Never);
                transactions.Verify(x => x.StopAsync(), Times.Never);
            }

            await handler.OnCircuitClosedAsync(null, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                session.Verify(x => x.Close(), Times.Once);
                session.VerifyNoOtherCalls();
                transactions.Verify(x => x.StopAsync(), Times.Once);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyCircuitClosureClosesSessionWhenCleanupFails(bool synchronous)
        {
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            session.Setup(x => x.Close());
            var transactions = new Mock<ITransactionLifetime>(MockBehavior.Strict);
            var failure = new InvalidOperationException("Cleanup failed");
            transactions.Setup(x => x.StopAsync()).Returns(() => synchronous ? throw failure : Task.FromException(failure));
            var handler = new SessionCircuitHandler(session.Object, transactions.Object);

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await handler.OnCircuitClosedAsync(null, CancellationToken.None), Throws.Exception.SameAs(failure));
                transactions.Verify(x => x.StopAsync(), Times.Once);
                session.Verify(x => x.Close(), Times.Once);
                session.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifyCircuitClosureClearsOnlyTheSharedServerAssembler()
        {
            await using var provider = TransactionSession.CreateProvider((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]", Encoding.UTF8, "application/json")
            }));
            var id = Guid.NewGuid();
            IAssembler local;
            ISession native;
            IElement canonical;
            await using (var scope = provider.CreateAsyncScope())
            {
                var session = scope.ServiceProvider.GetRequiredService<ISessionService>();
                var opened = await session.OpenAsync(new Uri("https://model.example/api"));
                Assert.That(opened.IsError, Is.False);
                local = scope.ServiceProvider.GetRequiredService<IAssembler>();
                native = scope.ServiceProvider.GetRequiredService<ISession>();
                local.Synchronize([new DtoNamespace { Id = id, ElementId = "library", DeclaredName = "Local" }]);
                native.Assembler.Synchronize([new DtoNamespace { Id = id, ElementId = "server", DeclaredName = "Remote" }]);
                canonical = local.Cache[id].Value;
                var handler = scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();

                await handler.OnCircuitClosedAsync(null, CancellationToken.None);
                Assert.That(session.ServerAddress, Is.Null);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(native.Assembler.Cache, Is.Empty);
                Assert.That(local.Cache[id].Value, Is.SameAs(canonical));
                Assert.That(local.Cache[id].Value.DeclaredName, Is.EqualTo("Local"));
            }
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
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            session.Setup(x => x.Close());
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var changes = new ChangeSet();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            var services = new ServiceCollection();
            services.AddApplicationServices();
            services.AddScoped(_ => TransactionSession.ReadyWorkspace());
            services.AddScoped(_ => commits.Object);
            services.AddScoped(_ => session.Object);
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var scope = provider.CreateScope();
            var transactions = scope.ServiceProvider.GetRequiredService<ITransactionService>();
            var handler = scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();
            var first = transactions.SubmitAsync(changes, "First");
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var queued = transactions.SubmitAsync(new ChangeSet(), "Queued");

            var shutdown = handler.OnCircuitClosedAsync(null, new CancellationToken(canceled: true));

            try
            {
                using (Assert.EnterMultipleScope())
                {
                    session.Verify(x => x.Close(), Times.Never);
                    Assert.That(shutdown.IsCompleted, Is.False);
                }
            }
            finally
            {
                completion.TrySetResult(rejected ? Error.Conflict("Server.Rejected", "Rejected") : new Commit());
            }
            var result = await first;
            await Assert.ThatAsync(async () => await queued, Throws.TypeOf<ObjectDisposedException>());
            await shutdown;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.EqualTo(rejected));
                Assert.That(transactions.IsCommitting, Is.False);
                await Assert.ThatAsync(async () => await transactions.SubmitAsync(new ChangeSet(), "After closure"), Throws.TypeOf<ObjectDisposedException>());
                session.Verify(x => x.Close(), Times.Once);
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
                commits.VerifyNoOtherCalls();
            }
        }
    }
}
