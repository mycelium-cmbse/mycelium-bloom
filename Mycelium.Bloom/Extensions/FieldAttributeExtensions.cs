// ------------------------------------------------------------------------------------------------
// <copyright file="FieldAttributeExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    /// <summary>
    /// Provides the attributes that a Blueprint field message needs to be referred to by <c>aria-describedby</c>.
    /// </summary>
    public static class FieldAttributeExtensions
    {
        /// <summary>
        /// Defines the attributes of the message of a field.
        /// </summary>
        /// <param name="id">The identifier of the message.</param>
        extension(string id)
        {
            /// <summary>
            /// Builds the additional attributes that give an identifier to a <c>BbFieldError</c> or a <c>BbFieldDescription</c>.
            /// Blueprint 3.17 ignores their <c>Id</c> parameter, so the identifier has to travel as an attribute for the control
            /// to describe itself by the message.
            /// </summary>
            /// <returns>The attributes, holding the identifier.</returns>
            public Dictionary<string, object> AsIdAttributes()
            {
                return new Dictionary<string, object> { ["id"] = id };
            }
        }
    }
}
