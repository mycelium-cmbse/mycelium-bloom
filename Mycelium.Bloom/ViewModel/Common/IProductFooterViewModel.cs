// ------------------------------------------------------------------------------------------------
// <copyright file="IProductFooterViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Common
{
    /// <summary>
    /// Defines the footer under the card of the start page: the links to the documentation and to the support, and the version
    /// of the running build.
    /// </summary>
    public interface IProductFooterViewModel
    {
        /// <summary>
        /// Gets the address of the documentation.
        /// </summary>
        Uri DocumentationUri { get; }

        /// <summary>
        /// Gets the address where users ask for support.
        /// </summary>
        Uri SupportUri { get; }

        /// <summary>
        /// Gets the version of the running build, prefixed with <c>v</c> and without the build metadata, such as <c>v0.1.1</c>.
        /// </summary>
        string Version { get; }
    }
}
