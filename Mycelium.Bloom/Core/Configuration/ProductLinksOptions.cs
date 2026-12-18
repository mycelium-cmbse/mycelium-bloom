// ------------------------------------------------------------------------------------------------
// <copyright file="ProductLinksOptions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Configuration
{
    using System;

    /// <summary>
    /// Provides the addresses of the documentation and of the support of Mycelium Bloom, which each deployment sets in its
    /// configuration or through an environment variable such as <c>ProductLinks__DocumentationUri</c>. Both must be absolute http
    /// or https addresses without a user name or a password, or the application does not start.
    /// </summary>
    public sealed class ProductLinksOptions
    {
        /// <summary>
        /// The configuration section containing the product links.
        /// </summary>
        public const string SectionName = "ProductLinks";

        /// <summary>
        /// Gets or sets the address of the documentation.
        /// </summary>
        public Uri DocumentationUri { get; set; }

        /// <summary>
        /// Gets or sets the address where users ask for support.
        /// </summary>
        public Uri SupportUri { get; set; }
    }
}
