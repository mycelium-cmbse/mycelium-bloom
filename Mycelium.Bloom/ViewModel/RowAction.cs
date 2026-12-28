// ------------------------------------------------------------------------------------------------
// <copyright file="RowAction.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes one entry of the action menu of a row: its label, whether it can be chosen, whether it removes something, and
    /// the command that runs it on the row.
    /// </summary>
    /// <typeparam name="TRow">The type of the row.</typeparam>
    /// <param name="Label">The label of the entry.</param>
    /// <param name="IsEnabled">A value indicating whether the entry can be chosen.</param>
    /// <param name="IsDestructive">A value indicating whether the entry removes something.</param>
    /// <param name="Command">The command that runs the entry on the row.</param>
    public sealed record RowAction<TRow>(string Label, bool IsEnabled, bool IsDestructive, ReactiveCommand<TRow, RxVoid> Command);
}
