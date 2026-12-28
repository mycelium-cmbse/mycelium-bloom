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
    /// Describes the confirmation that deletes the project of a row: it loads what the deletion removes, lets the deletion
    /// policy refuse it, asks for the name of the project and publishes the identifier of the deleted project.
    /// </summary>
    public interface IDeleteProjectDialogViewModel : IFormDialogViewModel<ProjectRowViewModel, Guid>
    {
        /// <summary>
        /// Gets what the deletion removes, or <see langword="null" /> while it loads or when it could not be loaded.
        /// </summary>
        ProjectDeletionImpact Impact { get; }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes is loading.
        /// </summary>
        bool IsLoadingImpact { get; }

        /// <summary>
        /// Gets a value indicating whether what the deletion removes could not be loaded.
        /// </summary>
        bool ImpactLoadFailed { get; }

        /// <summary>
        /// Gets or sets the name that the user types to confirm; the deletion runs only when it equals the project name.
        /// </summary>
        string TypedName { get; set; }

        /// <summary>
        /// Gets a value indicating whether loading what the deletion removes can be tried again now.
        /// </summary>
        bool CanRetry { get; }

        /// <summary>
        /// Gets the command that loads again what the deletion removes, after a failure.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> RetryCommand { get; }
    }
}
