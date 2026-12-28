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

    /// <summary>
    /// Describes the confirmation that moves the project of a row to the Archived lifecycle state and publishes the project
    /// in its new state.
    /// </summary>
    public interface IArchiveProjectDialogViewModel : IFormDialogViewModel<ProjectRowViewModel, FunctionalProject>
    {
    }
}
