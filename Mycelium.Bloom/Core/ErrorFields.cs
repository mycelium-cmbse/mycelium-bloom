// ------------------------------------------------------------------------------------------------
// <copyright file="ErrorFields.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core
{
    /// <summary>
    /// Defines the names of the fields that an error can concern, written in the <see cref="ErrorCodes.FieldKey" /> metadata of
    /// the error so that a form shows the refusal next to its field. A name is shared by every form that has such a field.
    /// </summary>
    public static class ErrorFields
    {
        /// <summary>
        /// The field that holds the name of an organization, of a project or of a person.
        /// </summary>
        public const string Name = "name";

        /// <summary>
        /// The field that holds the email address or the username of a person.
        /// </summary>
        public const string Identity = "identity";

        /// <summary>
        /// The field that holds the email address of an account.
        /// </summary>
        public const string Email = "email";
    }
}
