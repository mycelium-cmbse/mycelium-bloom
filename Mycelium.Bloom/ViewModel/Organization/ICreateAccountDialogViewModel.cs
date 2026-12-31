// ------------------------------------------------------------------------------------------------
// <copyright file="ICreateAccountDialogViewModel.cs" company="Starion Group S.A.">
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

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes the dialog that creates a user account in the organization, as an Organization Member (SSS-OA-USR-N35), and
    /// publishes the created account.
    /// </summary>
    public interface ICreateAccountDialogViewModel : IFormDialogViewModel<User>
    {
        /// <summary>
        /// Gets or sets the display name of the person.
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// Gets or sets the email address, which identifies the account.
        /// </summary>
        string Email { get; set; }

        /// <summary>
        /// Gets the reason why the name is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        Error? NameError { get; }

        /// <summary>
        /// Gets the reason why the email address is refused, or <see langword="null" /> while it is accepted or still untouched.
        /// </summary>
        Error? EmailError { get; }

        /// <summary>
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }
    }
}
