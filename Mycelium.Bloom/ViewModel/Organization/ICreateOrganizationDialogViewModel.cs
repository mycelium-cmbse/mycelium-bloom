// ------------------------------------------------------------------------------------------------
// <copyright file="ICreateOrganizationDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Model;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    /// <summary>
    /// Describes the dialog that creates an organization: the values typed and the organization created, with the role of the
    /// account in it.
    /// </summary>
    public interface ICreateOrganizationDialogViewModel : IFormDialogViewModel<AccountOrganization>
    {
        /// <summary>
        /// Gets or sets the name of the organization, from which the slug is proposed until the slug is typed.
        /// </summary>
        string Name { get; set; }

        /// <summary>
        /// Gets or sets the slug of the organization. A slug that is typed stops the proposal, and an emptied one brings it back
        /// with the next change of the name.
        /// </summary>
        string Slug { get; set; }

        /// <summary>
        /// Gets or sets the description of the organization, possibly empty.
        /// </summary>
        string Description { get; set; }

        /// <summary>
        /// Gets why the slug is refused, by its format or by the service, or <see langword="null" />.
        /// </summary>
        Error? SlugError { get; }

        /// <summary>
        /// Gets the command that clears the values and opens the dialog.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> OpenCommand { get; }
    }
}
