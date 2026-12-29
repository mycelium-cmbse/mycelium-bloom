// ------------------------------------------------------------------------------------------------
// <copyright file="RadioCardOption.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.RadioCardGroup
{
    /// <summary>
    /// Describes one card of a <see cref="RadioCardGroup{TValue}" />.
    /// </summary>
    /// <typeparam name="TValue">The type of the value that the card selects.</typeparam>
    /// <param name="Value">The value that choosing the card selects.</param>
    /// <param name="Title">The title of the card.</param>
    /// <param name="Description">The short explanation under the title.</param>
    /// <param name="Disabled">A value indicating whether the card cannot be chosen.</param>
    public sealed record RadioCardOption<TValue>(TValue Value, string Title, string Description, bool Disabled = false);
}
