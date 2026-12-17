// ------------------------------------------------------------------------------------------------
// <copyright file="SessionServiceCollectionExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;

    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    using SySML2.NET.REST;

    [TestFixture]
    public sealed class SessionServiceCollectionExtensionsTestFixture
    {
        [Test]
        public void VerifyTheSessionTimeoutComesFromTheConfiguration()
        {
            using var serviceProvider = CreateServiceProvider("00:00:05");
            using var scope = serviceProvider.CreateScope();
            using var client = serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(Session));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(client.Timeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
                Assert.That(scope.ServiceProvider.GetRequiredService<ISessionService>(), Is.InstanceOf<SessionService>());
            }
        }

        [TestCase("00:00:00")]
        [TestCase(null)]
        public void VerifyAMissingOrZeroTimeoutIsRefused(string requestTimeout)
        {
            using var serviceProvider = CreateServiceProvider(requestTimeout);

            Assert.That(() => serviceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(Session)), Throws.InstanceOf<OptionsValidationException>());
        }

        private static ServiceProvider CreateServiceProvider(string requestTimeout)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["ServerConnection:RequestTimeout"] = requestTimeout }).Build();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSessionServices(configuration);

            return services.BuildServiceProvider(validateScopes: true);
        }
    }
}
