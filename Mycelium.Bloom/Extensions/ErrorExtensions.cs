// ------------------------------------------------------------------------------------------------
// <copyright file="ErrorExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using ErrorOr;

    using Mycelium.Bloom.Core;

    /// <summary>
    /// Reads what an error tells beyond its shared code and its type, so that a screen can show a refusal next to the field it
    /// concerns without a code of its own.
    /// </summary>
    public static class ErrorExtensions
    {
        extension(Error error)
        {
            /// <summary>
            /// Gets the name of the field that the error concerns, or <see langword="null" /> when it concerns the whole form.
            /// </summary>
            public string Field => error.Metadata?.GetValueOrDefault(ErrorCodes.FieldKey) as string;
        }
    }
}
