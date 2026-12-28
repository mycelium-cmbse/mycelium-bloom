// ------------------------------------------------------------------------------------------------
// <copyright file="StringExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    /// <summary>
    /// Gives the collaborator colour that a text, such as a mail or a name, always maps to, so that avatars and organization
    /// tiles take their colours the same way.
    /// </summary>
    public static class StringExtensions
    {
        /// <summary>
        /// The number of collaborator colours that the design defines.
        /// </summary>
        private const int CollaboratorColorCount = 12;

        /// <summary>
        /// Defines the collaborator colour of a text.
        /// </summary>
        /// <param name="text">The text whose colour is read.</param>
        extension(string text)
        {
            /// <summary>
            /// Gets the number, from 1 to 12, of the collaborator colour of the text. The same text always gives the same colour.
            /// </summary>
            /// <returns>The number of the colour.</returns>
            /// <exception cref="ArgumentNullException">Thrown when the text is <see langword="null" />.</exception>
            public int GetCollaboratorColor()
            {
                ArgumentNullException.ThrowIfNull(text);

                return (int)(text.Aggregate(0u, (sum, letter) => unchecked(sum + letter)) % CollaboratorColorCount) + 1;
            }
        }
    }
}
