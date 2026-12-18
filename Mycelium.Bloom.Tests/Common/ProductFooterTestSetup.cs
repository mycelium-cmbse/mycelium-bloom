// ------------------------------------------------------------------------------------------------
// <copyright file="ProductFooterTestSetup.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Common
{
    using System;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.ViewModel.Common;

    /// <summary>
    /// Registers the footer of the start page for the tests that render a page built on it.
    /// </summary>
    internal static class ProductFooterTestSetup
    {
        /// <summary>
        /// Adds a footer state with sample documentation and support links.
        /// </summary>
        /// <param name="services">The services of the active bUnit context.</param>
        internal static void Configure(IServiceCollection services)
        {
            var footer = new Mock<IProductFooterViewModel>();
            footer.SetupGet(model => model.DocumentationUri).Returns(new Uri("https://docs.example.org/"));
            footer.SetupGet(model => model.SupportUri).Returns(new Uri("https://support.example.org/"));
            services.AddSingleton(footer.Object);
        }
    }
}
