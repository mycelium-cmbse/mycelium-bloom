// ------------------------------------------------------------------------------------------------
// <copyright file="ServerModelOptions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Configuration
{
    /// <summary>
    /// Provides strongly typed configuration for a project read from a SysML v2 model server.
    /// </summary>
    /// <remarks>
    /// When <see cref="Server" /> and <see cref="Project" /> are both set, Bloom shows that project instead of its sample
    /// model, and follows its new commits.
    /// </remarks>
    public sealed class ServerModelOptions
    {
        /// <summary>
        /// The configuration section containing the server model settings.
        /// </summary>
        public const string SectionName = "ServerModel";

        /// <summary>
        /// Gets or sets the absolute address of the SysML v2 model server.
        /// </summary>
        public Uri Server { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the project to show.
        /// </summary>
        public Guid Project { get; set; }

        /// <summary>
        /// Gets or sets the time between two checks of the head commit of the project.
        /// </summary>
        public TimeSpan RefreshInterval { get; set; } = TimeSpan.FromSeconds(15);

        /// <summary>
        /// Gets a value indicating whether a server project is configured.
        /// </summary>
        public bool IsConfigured => this.Server is not null && this.Project != Guid.Empty;
    }
}
