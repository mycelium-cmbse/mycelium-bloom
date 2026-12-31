// ------------------------------------------------------------------------------------------------
// <copyright file="IProjectDefaultsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.Bloom.Model.Enum;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes the defaults that an organization gives to the projects created afterwards, saved together.
    /// </summary>
    public interface IProjectDefaultsViewModel : ISettingsSectionViewModel
    {
        /// <summary>
        /// Gets or sets the chosen project deletion policy (SSS-OA-PROJ-PFY).
        /// </summary>
        ProjectDeletionPolicy DeletionPolicy { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether branching is on by default for a new project (SSS-OA-VC-BE2).
        /// </summary>
        bool BranchingEnabled { get; set; }

        /// <summary>
        /// Gets a value indicating whether a value differs from the saved one and no save is running.
        /// </summary>
        bool CanSave { get; }

        /// <summary>
        /// Gets a value indicating whether the changes can be cancelled, which waits for a running save.
        /// </summary>
        bool CanCancel { get; }

        /// <summary>
        /// Gets the command that saves the changed values.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }

        /// <summary>
        /// Gets the command that shows the saved values again.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> CancelCommand { get; }
    }
}
