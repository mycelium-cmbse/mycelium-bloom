// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaServiceCollectionExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Options;

    using Moq;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.ViewModel.Hypha;

    [TestFixture]
    public sealed class HyphaServiceCollectionExtensionsTestFixture
    {
        private const string EndpointKey = $"{HyphaOptions.SectionName}:{nameof(HyphaOptions.Endpoint)}";

        [Test]
        public void VerifyAddHyphaServicesRejectsNullArguments()
        {
            IServiceCollection services = null;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => services.AddHyphaServices(CreateConfiguration("http://localhost:5180/")), Throws.ArgumentNullException);
                Assert.That(() => new ServiceCollection().AddHyphaServices(null), Throws.ArgumentNullException);
            }
        }

        [TestCase("http://localhost:5180/")]
        [TestCase("http://localhost:5180")]
        public void VerifyTheFabricAddressIsBoundAndTheClientIsRegistered(string endpoint)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddHyphaServices(CreateConfiguration(endpoint));

            using var serviceProvider = services.BuildServiceProvider(validateScopes: true);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate(), Throws.Nothing);
                Assert.That(serviceProvider.GetRequiredService<IOptions<HyphaOptions>>().Value.Endpoint, Is.EqualTo(new Uri(endpoint)));
                Assert.That(serviceProvider.GetRequiredService<IHyphaClient>(), Is.TypeOf<HyphaClient>());
                Assert.That(serviceProvider.GetRequiredService<IFabricAppClient>(), Is.TypeOf<FabricAppClient>());
            }
        }

        [Test]
        public void VerifyEachAppGetsItsOwnViewModelInTheConversationOfItsCircuit()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddHyphaServices(CreateConfiguration("http://localhost:5180/"));
            var conversation = Mock.Of<IHyphaPanelViewModel>();
            services.AddScoped(_ => conversation);

            using var serviceProvider = services.BuildServiceProvider(validateScopes: true);
            using var scope = serviceProvider.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<Func<HyphaApp, IMcpAppViewModel>>();
            var review = new HyphaApp("app-1", "ui://fabric/review-batch.html", default, default);
            var tradeOff = new HyphaApp("app-2", "ui://fabric/trade-off.html", default, default);

            var first = factory(review);
            var second = factory(tradeOff);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first, Is.TypeOf<McpAppViewModel>());
                Assert.That(first.App, Is.SameAs(review));
                Assert.That(second.App, Is.SameAs(tradeOff));
                Assert.That(second, Is.Not.SameAs(first));
            }
        }

        [TestCase(null)]
        [TestCase("localhost:5180/hypha")]
        public void VerifyAMissingOrRelativeFabricAddressStopsTheStart(string endpoint)
        {
            var services = new ServiceCollection();
            services.AddHyphaServices(CreateConfiguration(endpoint));

            using var serviceProvider = services.BuildServiceProvider(validateScopes: true);

            Assert.That(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate(), Throws.InstanceOf<OptionsValidationException>());
        }

        private static IConfiguration CreateConfiguration(string endpoint)
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { [EndpointKey] = endpoint })
                .Build();
        }
    }
}
