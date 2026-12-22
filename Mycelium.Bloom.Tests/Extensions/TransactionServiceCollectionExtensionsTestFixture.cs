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

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    using SysML2.NET.Dal;

    using SySML2.NET.REST;

    [TestFixture]
    public sealed class TransactionServiceCollectionExtensionsTestFixture
    {
        [Test]
        public void VerifyAddApplicationServicesUsesOneSessionAndIndependentCircuitOwners()
        {
            var services = new ServiceCollection();
            services.AddSessionServices(new ConfigurationBuilder().Build());
            services.AddApplicationServices();
            using var provider = services.BuildServiceProvider(validateScopes: true);
            using var first = provider.CreateScope();
            using var second = provider.CreateScope();
            var session = first.ServiceProvider.GetRequiredService<ISession>();
            var sdk = first.ServiceProvider.GetRequiredService<ISessionService>();
            var transactions = first.ServiceProvider.GetRequiredService<ITransactionService>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.ServiceProvider.GetService<ISessionContext>(), Is.Null);
                Assert.That(first.ServiceProvider.GetRequiredService<ISessionService>(), Is.TypeOf<SessionService>());
                Assert.That(first.ServiceProvider.GetRequiredService<ICommitService>(), Is.TypeOf<CommitService>());
                Assert.That(first.ServiceProvider.GetRequiredService<ITransactionService>(), Is.SameAs(transactions));
                Assert.That(first.ServiceProvider.GetRequiredService<ITransactionLifetime>(), Is.SameAs(transactions));
                Assert.That(first.ServiceProvider.GetRequiredService<ISessionService>(), Is.SameAs(sdk));
                Assert.That(second.ServiceProvider.GetRequiredService<ITransactionService>(), Is.Not.SameAs(transactions));
                Assert.That(second.ServiceProvider.GetRequiredService<ISession>(), Is.Not.SameAs(session));
                Assert.That(second.ServiceProvider.GetRequiredService<ISessionService>(), Is.Not.SameAs(first.ServiceProvider.GetRequiredService<ISessionService>()));
                Assert.That(session.Assembler, Is.Not.SameAs(first.ServiceProvider.GetRequiredService<IAssembler>()));
                Assert.That(services.Count(x => x.ServiceType == typeof(ISessionService)), Is.EqualTo(1));
                Assert.That(services.Count(x => x.ServiceType == typeof(ISession)), Is.EqualTo(1));
                Assert.That(first.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Count(), Is.EqualTo(1));
            }
        }

        [Test]
        public void VerifyTransactionServiceRequiresRegisteredSession()
        {
            var services = new ServiceCollection();
            services.AddSessionServices(new ConfigurationBuilder().Build());
            services.AddApplicationServices();
            services.RemoveAll<ISessionService>();
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            Assert.That(() => scope.ServiceProvider.GetRequiredService<ITransactionService>(), Throws.InvalidOperationException);
        }

        [Test]
        public void VerifyAddSessionServicesRejectsNullCollection()
        {
            IServiceCollection services = null;
            Assert.That(() => services.AddSessionServices(new ConfigurationBuilder().Build()), Throws.ArgumentNullException);
        }
    }
}
