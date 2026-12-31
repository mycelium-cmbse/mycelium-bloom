// ------------------------------------------------------------------------------------------------
// <copyright file="IDeleteAccountDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Describes the confirmation that deletes the account of a member for good once their email address is typed
    /// (SSS-OA-USR-N35), and publishes the identifier of the account.
    /// </summary>
    public interface IDeleteAccountDialogViewModel : IMemberDialogViewModel<Guid>
    {
        /// <summary>
        /// Gets or sets the email address typed to confirm.
        /// </summary>
        string TypedEmail { get; set; }
    }
}
