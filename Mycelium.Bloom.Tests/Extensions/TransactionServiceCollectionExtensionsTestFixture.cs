// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionServiceCollectionExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    using SysML2.NET.Dal;

    using SySML2.NET.REST;

    using DtoNamespace = SysML2.NET.Core.DTO.Root.Namespaces.Namespace;

    [TestFixture]
    public sealed class TransactionServiceCollectionExtensionsTestFixture
    {
        [Test]
        public void VerifyAddApplicationServicesUsesOneSessionAndIndependentCircuitOwners()
        {
            var services = new ServiceCollection();
            services.AddApplicationServices();
            services.AddSessionServices();
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var first = provider.CreateScope();
            using var second = provider.CreateScope();
            var session = first.ServiceProvider.GetRequiredService<ISession>();
            var context = first.ServiceProvider.GetRequiredService<IWorkspaceContextService>();
            var transactions = first.ServiceProvider.GetRequiredService<ITransactionService>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.ServiceProvider.GetRequiredService<ISessionContext>(), Is.SameAs(session));
                Assert.That(first.ServiceProvider.GetRequiredService<ISessionService>(), Is.TypeOf<SessionService>());
                Assert.That(first.ServiceProvider.GetRequiredService<ICommitService>(), Is.TypeOf<CommitService>());
                Assert.That(first.ServiceProvider.GetRequiredService<ITransactionService>(), Is.SameAs(transactions));
                Assert.That(first.ServiceProvider.GetRequiredService<ITransactionLifetime>(), Is.SameAs(transactions));
                Assert.That(first.ServiceProvider.GetRequiredService<IWorkspaceContextService>(), Is.SameAs(context));
                Assert.That(second.ServiceProvider.GetRequiredService<ITransactionService>(), Is.Not.SameAs(transactions));
                Assert.That(second.ServiceProvider.GetRequiredService<IWorkspaceContextService>(), Is.Not.SameAs(context));
                Assert.That(second.ServiceProvider.GetRequiredService<ISession>(), Is.Not.SameAs(session));
                Assert.That(second.ServiceProvider.GetRequiredService<ISessionService>(), Is.Not.SameAs(first.ServiceProvider.GetRequiredService<ISessionService>()));
                Assert.That(session.Assembler, Is.Not.SameAs(first.ServiceProvider.GetRequiredService<IAssembler>()));
                Assert.That(services.Count(x => x.ServiceType == typeof(ISessionService)), Is.EqualTo(1));
                Assert.That(services.Count(x => x.ServiceType == typeof(ISession)), Is.EqualTo(1));
                Assert.That(first.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Count(), Is.EqualTo(1));
            }
        }

        [Test]
        public void VerifyTransactionServiceRequiresRegisteredWorkspaceContext()
        {
            var services = new ServiceCollection();
            services.AddApplicationServices();
            services.RemoveAll<IWorkspaceContextService>();
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            Assert.That(() => scope.ServiceProvider.GetRequiredService<ITransactionService>(), Throws.InvalidOperationException);
        }

        [Test]
        public async Task VerifyCircuitClosureClearsOnlyTheSharedServerAssembler()
        {
            var services = new ServiceCollection();
            services.AddApplicationServices();
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var scope = provider.CreateScope();
            var local = scope.ServiceProvider.GetRequiredService<IAssembler>();
            var native = scope.ServiceProvider.GetRequiredService<ISession>();
            var id = Guid.NewGuid();
            local.Synchronize([new DtoNamespace { Id = id, ElementId = "library", DeclaredName = "Local" }]);
            native.Assembler.Synchronize([new DtoNamespace { Id = id, ElementId = "server", DeclaredName = "Remote" }]);
            var canonical = local.Cache[id].Value;
            var handler = scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();

            await handler.OnCircuitClosedAsync(null, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(native.Assembler.Cache, Is.Empty);
                Assert.That(local.Cache[id].Value, Is.SameAs(canonical));
                Assert.That(local.Cache[id].Value.DeclaredName, Is.EqualTo("Local"));
            }
        }

        [Test]
        public void VerifyAddSessionServicesRejectsNullCollection()
        {
            IServiceCollection services = null;
            Assert.That(() => services.AddSessionServices(), Throws.ArgumentNullException);
        }
    }
}
