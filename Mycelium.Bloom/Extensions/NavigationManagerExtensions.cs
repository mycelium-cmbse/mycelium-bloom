// ------------------------------------------------------------------------------------------------
// <copyright file="NavigationManagerExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Reads the base address of the application, which names the connected server when the page works on one.
    /// </summary>
    public static class NavigationManagerExtensions
    {
        /// <summary>
        /// Defines what the application reads from its base address.
        /// </summary>
        /// <param name="navigation">The navigation manager whose base address is read.</param>
        extension(NavigationManager navigation)
        {
            /// <summary>
            /// Gets the path of the base address, <c>/</c> or <c>/{server}/</c>.
            /// </summary>
            public string BasePath => new Uri(navigation.BaseUri).AbsolutePath;
        }
    }
}
