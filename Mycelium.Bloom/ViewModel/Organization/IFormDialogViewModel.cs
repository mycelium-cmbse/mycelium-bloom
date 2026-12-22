// ------------------------------------------------------------------------------------------------
// <copyright file="IFormDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.ComponentModel;

    using ErrorOr;

    /// <summary>
    /// Describes what every dialog that sends a form shares: whether it is open, whether a request runs and why the last
    /// request was refused.
    /// </summary>
    public interface IFormDialogViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets or sets a value indicating whether the dialog is open. Closing it is ignored while a request runs.
        /// </summary>
        bool IsOpen { get; set; }

        /// <summary>
        /// Gets a value indicating whether a request runs.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets why the last request was refused or failed, or an empty list.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the first error that no field of the dialog shows, shown for the whole dialog, or <see langword="null" />.
        /// </summary>
        Error? DialogError { get; }
    }
}
