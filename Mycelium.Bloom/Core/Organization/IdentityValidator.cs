// ------------------------------------------------------------------------------------------------
// <copyright file="IdentityValidator.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization
{
    using System.Text.RegularExpressions;

    /// <summary>
    /// Tells whether a typed identity has the form of an email address or of a username. It checks the form only:
    /// whether the account exists is the business of the services.
    /// </summary>
    public static partial class IdentityValidator
    {
        /// <summary>
        /// Tells whether a text has the form of an email address (one at sign, a local part and a domain
        /// with a dot, no space) or of a username (two or more letters, digits, dots, dashes or underscores), as an
        /// invitation accepts (SSS-FB-AUTH-L0Z).
        /// </summary>
        /// <param name="text">The trimmed text.</param>
        /// <returns><see langword="true" /> when the text has the form of an email address or of a username.</returns>
        public static bool IsEmailOrUsername(string text)
        {
            return IsEmail(text) || (text is not null && UsernamePattern().IsMatch(text));
        }

        /// <summary>
        /// Tells whether a text has the form of an email address: one at sign, a local part and a domain with a dot, no space.
        /// </summary>
        /// <param name="text">The trimmed text.</param>
        /// <returns><see langword="true" /> when the text has the form of an email address.</returns>
        public static bool IsEmail(string text)
        {
            return text is not null && EmailPattern().IsMatch(text);
        }

        /// <summary>
        /// Gets the pattern of an email address.
        /// </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
        private static partial Regex EmailPattern();

        /// <summary>
        /// Gets the pattern of a username.
        /// </summary>
        /// <returns>The pattern.</returns>
        [GeneratedRegex(@"^[A-Za-z0-9._-]{2,}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
        private static partial Regex UsernamePattern();
    }
}
