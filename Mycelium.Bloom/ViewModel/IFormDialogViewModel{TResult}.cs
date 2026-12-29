// ------------------------------------------------------------------------------------------------
// <copyright file="IFormDialogViewModel{TResult}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    /// <summary>
    /// Describes a dialog that sends a form and tells who listens what the request returned.
    /// </summary>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public interface IFormDialogViewModel<out TResult> : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the stream of what the accepted requests returned, published before the dialog closes.
        /// </summary>
        IObservable<TResult> Results { get; }
    }
}
