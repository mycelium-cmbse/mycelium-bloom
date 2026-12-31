// ------------------------------------------------------------------------------------------------
// <copyright file="SlugExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Writes a text as the slug that designates an organization in an address.
    /// </summary>
    public static class SlugExtensions
    {
        /// <summary>
        /// The Latin letters that Unicode does not split into a letter and an accent, with the letters that replace them.
        /// </summary>
        private static readonly Dictionary<char, string> UnsplitLetters = new() { ['ß'] = "ss", ['æ'] = "ae", ['œ'] = "oe", ['ø'] = "o", ['ł'] = "l", ['đ'] = "d", ['ð'] = "d", ['þ'] = "th" };

        /// <summary>
        /// Defines the slug of a text.
        /// </summary>
        /// <param name="text">The text, or <see langword="null" />.</param>
        extension(string text)
        {
            /// <summary>
            /// Turns the text into a slug: lower case letters and digits without accents, with one dash for each run of any other
            /// character between them. A slug gives itself back, which tells whether a text already is one.
            /// </summary>
            /// <param name="maxLength">The longest slug to return; a longer one is cut.</param>
            /// <returns>The slug, which is empty when the text holds no Latin letter or digit.</returns>
            public string ToSlug(int maxLength)
            {
                var slug = new StringBuilder();

                foreach (var character in (text ?? string.Empty).ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
                {
                    if (char.IsAsciiLetterOrDigit(character))
                    {
                        slug.Append(character);
                    }
                    else if (UnsplitLetters.TryGetValue(character, out var letters))
                    {
                        slug.Append(letters);
                    }
                    else if (slug.Length > 0 && slug[^1] != '-')
                    {
                        slug.Append('-');
                    }
                }

                return slug.ToString(0, Math.Min(slug.Length, maxLength)).TrimEnd('-');
            }
        }
    }
}
