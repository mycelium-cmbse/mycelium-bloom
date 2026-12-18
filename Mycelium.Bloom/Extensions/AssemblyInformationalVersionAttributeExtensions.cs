// ------------------------------------------------------------------------------------------------
// <copyright file="AssemblyInformationalVersionAttributeExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using System.Reflection;

    /// <summary>
    /// Reads the version of a build from its <see cref="AssemblyInformationalVersionAttribute" />.
    /// </summary>
    public static class AssemblyInformationalVersionAttributeExtensions
    {
        /// <summary>
        /// Defines how the informational version of a build becomes the version shown to the users.
        /// </summary>
        /// <param name="attribute">The informational version of the build.</param>
        extension(AssemblyInformationalVersionAttribute attribute)
        {
            /// <summary>
            /// Gets the version of the build without the build metadata that the SDK appends after a <c>+</c>, such as the
            /// commit of the source, so that <c>0.1.1+5a95e916</c> reads <c>0.1.1</c>.
            /// </summary>
            public string ProductVersion => attribute.InformationalVersion.Split('+')[0];
        }
    }
}
