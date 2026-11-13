// ------------------------------------------------------------------------------------------------
// <copyright file="ServerConnectionOptions.cs" company="Starion Group S.A.">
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
    /// Provides the settings of the connection to a model server, which each deployment sets in its configuration or through
    /// an environment variable such as <c>ServerConnection__RequestTimeout</c>.
    /// </summary>
    public sealed class ServerConnectionOptions
    {
        /// <summary>
        /// The configuration section containing the server connection settings.
        /// </summary>
        public const string SectionName = "ServerConnection";

        /// <summary>
        /// Gets or sets the time a server has to answer one request before it is considered unreachable.
        /// </summary>
        public TimeSpan RequestTimeout { get; set; }
    }
}
