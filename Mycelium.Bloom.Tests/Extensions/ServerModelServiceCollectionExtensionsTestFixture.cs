// ------------------------------------------------------------------------------------------------
// <copyright file="ServerModelServiceCollectionExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Extensions;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

    [TestFixture]
    public sealed class ServerModelServiceCollectionExtensionsTestFixture
    {
        private const string ServerKey = $"{ServerModelOptions.SectionName}:{nameof(ServerModelOptions.Server)}";

        private const string ProjectKey = $"{ServerModelOptions.SectionName}:{nameof(ServerModelOptions.Project)}";

        private const string ProjectId = "0193b8a2-5f4e-7c1d-9a3b-2e6f8d4c1a70";

        [Test]
        public void VerifyAddServerModelServicesRejectsNullArguments()
        {
            IServiceCollection services = null;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => services.AddServerModelServices(CreateConfiguration()), Throws.ArgumentNullException);
                Assert.That(() => new ServiceCollection().AddServerModelServices(null), Throws.ArgumentNullException);
            }
        }

        [TestCase(null, null, false)]
        [TestCase("https://models.example.com/", ProjectId, true)]
        public void VerifyEachCircuitGetsTheModelOfTheConfiguredProject(string server, string project, bool isServerProject)
        {
            using var serviceProvider = CreateServiceProvider(CreateConfiguration(server, project));
            using var firstCircuit = serviceProvider.CreateScope();
            using var secondCircuit = serviceProvider.CreateScope();

            var projectModel = firstCircuit.ServiceProvider.GetRequiredService<IProjectModelService>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate(), Throws.Nothing);
                Assert.That(projectModel, Is.TypeOf<ProjectModelService>());
                Assert.That(projectModel.IsServerProject, Is.EqualTo(isServerProject));
                Assert.That(firstCircuit.ServiceProvider.GetRequiredService<IProjectModelService>(), Is.SameAs(projectModel));
                Assert.That(secondCircuit.ServiceProvider.GetRequiredService<IProjectModelService>(), Is.Not.SameAs(projectModel));
                Assert.That(firstCircuit.ServiceProvider.GetRequiredService<IServerProjectReader>(), Is.TypeOf<ServerProjectReader>());
            }
        }

        [TestCase("https://models.example.com/", null)]
        [TestCase(null, ProjectId)]
        [TestCase("ftp://models.example.com/", ProjectId)]
        public void VerifyAnIncompleteServerProjectFailsAtStartup(string server, string project)
        {
            using var serviceProvider = CreateServiceProvider(CreateConfiguration(server, project));

            Assert.That(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate(), Throws.InstanceOf<OptionsValidationException>());
        }

        private static ServiceProvider CreateServiceProvider(IConfiguration configuration)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddScoped<IAssembler, Assembler>();
            services.AddScoped<IDeSerializer, DeSerializer>();
            services.AddServerModelServices(configuration);

            return services.BuildServiceProvider(validateScopes: true);
        }

        private static IConfiguration CreateConfiguration(string server = null, string project = null)
        {
            var values = new Dictionary<string, string>();

            if (server is not null)
            {
                values[ServerKey] = server;
            }

            if (project is not null)
            {
                values[ProjectKey] = project;
            }

            return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        }
    }
}
