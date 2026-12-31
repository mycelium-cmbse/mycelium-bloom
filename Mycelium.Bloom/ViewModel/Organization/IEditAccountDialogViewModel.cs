// ------------------------------------------------------------------------------------------------
// <copyright file="IEditAccountDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.SDK.POCO;

    /// <summary>
    /// Describes the dialog that changes the display name of an account (SSS-OA-USR-N35) and publishes the renamed account.
    /// The email address identifies the account and does not change.
    /// </summary>
    public interface IEditAccountDialogViewModel : IMemberDialogViewModel<User>
    {
        /// <summary>
        /// Gets or sets the display name of the person.
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// Gets the reason why the name is refused, or <see langword="null" />.
        /// </summary>
        Error? NameError { get; }
    }
}
