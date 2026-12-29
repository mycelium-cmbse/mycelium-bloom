// ------------------------------------------------------------------------------------------------
// <copyright file="IFormDialogViewModel{TSubject,TResult}.cs" company="Starion Group S.A.">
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
    /// Describes a dialog that opens on one row, such as a project to archive or a member whose role changes, and remembers it.
    /// </summary>
    /// <typeparam name="TSubject">The type of the row that the dialog acts on.</typeparam>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public interface IFormDialogViewModel<TSubject, out TResult> : IFormDialogViewModel<TResult>
    {
        /// <summary>
        /// Gets the row that the dialog acts on, or <see langword="null" /> before it is opened.
        /// </summary>
        TSubject Subject { get; }

        /// <summary>
        /// Gets the command that opens the dialog on a row, clearing what the previous opening left.
        /// </summary>
        ReactiveCommand<TSubject, RxVoid> OpenCommand { get; }
    }
}
