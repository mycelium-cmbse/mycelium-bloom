// ------------------------------------------------------------------------------------------------
// <copyright file="InvitationErrors.cs" company="Starion Group S.A.">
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
    /// Defines the errors of the invitation form, whose descriptions are the words that the dialog shows next to the field.
    /// </summary>
    public static class InvitationErrors
    {
        /// <summary>
        /// The identity of the person to invite is empty.
        /// </summary>
        public static readonly Error IdentityMissing = Error.Validation(ErrorCodes.Validation, "Enter an email address or a username.", IdentityMetadata());

        /// <summary>
        /// The identity of the person to invite is neither an email address nor a username.
        /// </summary>
        public static readonly Error IdentityInvalid = Error.Validation(ErrorCodes.Validation, "Enter a valid email address or username.", IdentityMetadata());

        /// <summary>
        /// Creates the metadata that ties an error to the identity field, one dictionary per error so that no error shares a
        /// mutable instance.
        /// </summary>
        /// <returns>The metadata.</returns>
        private static Dictionary<string, object> IdentityMetadata()
        {
            return new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Identity };
        }
    }
}
