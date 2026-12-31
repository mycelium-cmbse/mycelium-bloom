// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationErrors.cs" company="Starion Group S.A.">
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
    /// Defines the errors of the slug of an organization, whose descriptions are the words that a form shows next to the field.
    /// </summary>
    public static class OrganizationErrors
    {
        /// <summary>
        /// The slug holds characters that an address of an organization cannot have, or is too long.
        /// </summary>
        public static readonly Error SlugInvalid = Error.Validation(ErrorCodes.Validation, $"Use lowercase letters, digits and single dashes, {OrganizationRoutes.MaxSlugLength} characters at most.", SlugMetadata());

        /// <summary>
        /// The slug designates another organization.
        /// </summary>
        public static readonly Error SlugTaken = Error.Conflict(ErrorCodes.Conflict, "This URL is already used by another organization.", SlugMetadata());

        /// <summary>
        /// Creates the metadata that ties an error to the slug field, one dictionary per error so that no error shares a mutable
        /// instance.
        /// </summary>
        /// <returns>The metadata.</returns>
        private static Dictionary<string, object> SlugMetadata()
        {
            return new Dictionary<string, object> { [ErrorCodes.FieldKey] = ErrorFields.Slug };
        }
    }
}
