// ------------------------------------------------------------------------------------------------
// <copyright file="Int32Extensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using System.Globalization;

    /// <summary>
    /// Gives the style that paints a collaborator colour, so that avatars and organization tiles build it the same way.
    /// </summary>
    public static class Int32Extensions
    {
        /// <summary>
        /// Defines the style of a collaborator colour.
        /// </summary>
        /// <param name="collaboratorColor">The number, from 1 to 12, of the collaborator colour.</param>
        extension(int collaboratorColor)
        {
            /// <summary>
            /// Gets the style that paints the background with the collaborator colour of the design package.
            /// </summary>
            /// <returns>The style.</returns>
            public string GetCollaboratorBackgroundStyle()
            {
                return string.Create(CultureInfo.InvariantCulture, $"background: var(--collaborator-c{collaboratorColor:D2})");
            }
        }
    }
}
