// ------------------------------------------------------------------------------------------------
// <copyright file="ProductFooterServiceCollectionExtensionsTestFixture.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.ViewModel.Common;

    [TestFixture]
    public sealed class ProductFooterServiceCollectionExtensionsTestFixture
    {
        [Test]
        public void VerifyTheFooterShowsTheConfiguredLinksAndTheVersionOfTheBuild()
        {
            using var serviceProvider = CreateServiceProvider("https://docs.example.org/bloom", "http://support.example.org/");
            var footer = serviceProvider.GetRequiredService<IProductFooterViewModel>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(footer.DocumentationUri, Is.EqualTo(new Uri("https://docs.example.org/bloom")));
                Assert.That(footer.SupportUri, Is.EqualTo(new Uri("http://support.example.org/")));
                Assert.That(footer.Version, Does.Match(@"^v\d+\.\d+\.\d+[^+]*$"));
            }
        }

        [TestCase(null, "https://support.example.org/")]
        [TestCase("docs/index.html", "https://support.example.org/")]
        [TestCase("https://docs.example.org/", null)]
        [TestCase("https://docs.example.org/", "ftp://support.example.org/")]
        [TestCase("https://docs.example.org/", "https://user:secret@support.example.org/")]
        public void VerifyALinkThatIsNotAnAbsoluteWebAddressIsRefused(string documentationUri, string supportUri)
        {
            using var serviceProvider = CreateServiceProvider(documentationUri, supportUri);

            Assert.That(() => serviceProvider.GetRequiredService<IProductFooterViewModel>(), Throws.InstanceOf<OptionsValidationException>());
        }

        private static ServiceProvider CreateServiceProvider(string documentationUri, string supportUri)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["ProductLinks:DocumentationUri"] = documentationUri, ["ProductLinks:SupportUri"] = supportUri }).Build();
            var services = new ServiceCollection();
            services.AddProductFooter(configuration);

            return services.BuildServiceProvider(validateScopes: true);
        }
    }
}
