// ------------------------------------------------------------------------------------------------
// <copyright file="AccountErrors.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization
{
    using ErrorOr;

    /// <summary>
    /// Defines the errors of the account forms, whose descriptions are the words that the dialogs show next to the field.
    /// </summary>
    public static class AccountErrors
    {
        /// <summary>
        /// The name of the person is empty.
        /// </summary>
        public static readonly Error NameMissing = Error.Validation(ErrorCodes.Validation, "Enter the full name.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Name });

        /// <summary>
        /// The email address of the account is empty.
        /// </summary>
        public static readonly Error EmailMissing = Error.Validation(ErrorCodes.Validation, "Enter an email address.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Email });

        /// <summary>
        /// The email address of the account does not have the form of one.
        /// </summary>
        public static readonly Error EmailInvalid = Error.Validation(ErrorCodes.Validation, "Enter a valid email address.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Email });

        /// <summary>
        /// Tells why the trimmed name of a person is not accepted.
        /// </summary>
        /// <param name="name">The trimmed name.</param>
        /// <returns>The error, or <see langword="null" /> when the name is accepted.</returns>
        public static Error? CheckName(string name)
        {
            return string.IsNullOrEmpty(name) ? NameMissing : null;
        }
    }
}
