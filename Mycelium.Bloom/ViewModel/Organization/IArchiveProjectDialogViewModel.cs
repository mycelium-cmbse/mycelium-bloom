// ------------------------------------------------------------------------------------------------
// <copyright file="IArchiveProjectDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.SDK.POCO;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the confirmation that moves a project to the Archived lifecycle state.
    /// </summary>
    public interface IArchiveProjectDialogViewModel : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the row of the project to archive, or <see langword="null" /> until the dialog has been opened.
        /// </summary>
        ProjectRowViewModel Project { get; }

        /// <summary>
        /// Gets the projects that were archived through the dialog, each in its new state.
        /// </summary>
        IObservable<FunctionalProject> Archived { get; }

        /// <summary>
        /// Gets the command that opens the dialog for the project of a row.
        /// </summary>
        ReactiveCommand<ProjectRowViewModel, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Gets the command that archives the project and closes the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> ConfirmCommand { get; }
    }
}
