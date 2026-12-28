// ------------------------------------------------------------------------------------------------
// <copyright file="IFormDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    using System.ComponentModel;

    using ErrorOr;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes what the view of every dialog that sends a form binds: whether it is open, whether a request runs, why the
    /// last request was refused, and the commands that submit and close it.
    /// </summary>
    public interface IFormDialogViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether the dialog is open.
        /// </summary>
        bool IsOpen { get; }

        /// <summary>
        /// Gets a value indicating whether a request runs.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the first error that no field of the dialog shows, shown for the whole dialog, or <see langword="null" />.
        /// </summary>
        Error? DialogError { get; }

        /// <summary>
        /// Gets a value indicating whether the form can be sent now, fed by <see cref="SubmitCommand" />.
        /// </summary>
        bool CanSubmit { get; }

        /// <summary>
        /// Gets a value indicating whether the dialog can be closed now, which it cannot while a request runs.
        /// </summary>
        bool CanClose { get; }

        /// <summary>
        /// Gets the command that sends the form.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> SubmitCommand { get; }

        /// <summary>
        /// Gets the command that closes the dialog without sending it.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> CloseCommand { get; }
    }
}
