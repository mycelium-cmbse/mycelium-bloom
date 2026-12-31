// ------------------------------------------------------------------------------------------------
// <copyright file="IMemberAccessDialogViewModel.cs" company="Starion Group S.A.">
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
    /// Describes the confirmation that deactivates an active member or reactivates a deactivated one (SSS-OA-USR-N35), and
    /// publishes the member in their new state.
    /// </summary>
    public interface IMemberAccessDialogViewModel : IMemberDialogViewModel<User>
    {
        /// <summary>
        /// Gets a value indicating whether the dialog gives the access back instead of taking it away.
        /// </summary>
        bool IsReactivation { get; }
    }
}
