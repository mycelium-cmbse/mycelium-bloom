// ------------------------------------------------------------------------------------------------
// <copyright file="ProductFooterViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Common
{
    using System.Reflection;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;

    /// <summary>
    /// Holds the footer under the card of the start page: the links that the deployment configures and the version of the
    /// running build. Both are fixed for the life of the application, so the footer is shared by every circuit.
    /// </summary>
    public sealed class ProductFooterViewModel : IProductFooterViewModel
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ProductFooterViewModel" /> class.
        /// </summary>
        /// <param name="options">The product links of the deployment.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="options" /> is <see langword="null" />.</exception>
        public ProductFooterViewModel(IOptions<ProductLinksOptions> options)
        {
            ArgumentNullException.ThrowIfNull(options);

            this.DocumentationUri = options.Value.DocumentationUri;
            this.SupportUri = options.Value.SupportUri;
            this.Version = $"v{typeof(ProductFooterViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().ProductVersion}";
        }

        /// <summary>
        /// Gets the address of the documentation.
        /// </summary>
        public Uri DocumentationUri { get; }

        /// <summary>
        /// Gets the address where users ask for support.
        /// </summary>
        public Uri SupportUri { get; }

        /// <summary>
        /// Gets the version of the running build, prefixed with <c>v</c> and without the build metadata, such as <c>v0.1.1</c>.
        /// </summary>
        public string Version { get; }
    }
}
