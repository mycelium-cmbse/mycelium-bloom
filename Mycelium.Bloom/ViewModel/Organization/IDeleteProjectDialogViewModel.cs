// ------------------------------------------------------------------------------------------------
// <copyright file="IDeleteProjectDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the confirmation that deletes a project once it has shown what the deletion removes and the projects that use
    /// it.
    /// </summary>
    public interface IDeleteProjectDialogViewModel : IFormDialogViewModel
    {
        /// <summary>
        /// Gets the row of the project to delete, or <see langword="null" /> until the dialog has been opened.
        /// </summary>
        ProjectRowViewModel Project { get; }

        /// <summary>
        /// Gets what the deletion removes, or <see langword="null" /> while it loads or when it could not be loaded.
        /// </summary>
        ProjectDeletionImpact Impact { get; }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes is loading; the dialog can be closed meanwhile.
        /// </summary>
        bool IsLoadingImpact { get; }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes could not be loaded, so that the dialog offers to load it
        /// again instead of the name to type.
        /// </summary>
        bool ImpactLoadFailed { get; }

        /// <summary>
        /// Gets a value indicating whether the confirm button may run: the impact is loaded and the deletion policy does not
        /// block the deletion, or the impact failed to load and can be loaded again.
        /// </summary>
        bool CanConfirm { get; }

        /// <summary>
        /// Gets the identifiers of the projects that were deleted through the dialog.
        /// </summary>
        IObservable<Guid> Deleted { get; }

        /// <summary>
        /// Gets the command that opens the dialog for the project of a row and loads what its deletion removes.
        /// </summary>
        ReactiveCommand<ProjectRowViewModel, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Gets the command that deletes the project and closes the dialog, or loads the impact again when it failed to load.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> ConfirmCommand { get; }
    }
}
