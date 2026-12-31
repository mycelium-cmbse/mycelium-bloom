// ------------------------------------------------------------------------------------------------
// <copyright file="IAccountOrganizationsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Collections.ObjectModel;
    using System.ComponentModel;

    using DynamicData;

    using ErrorOr;

    /// <summary>
    /// Holds the organizations of the current account, shown as cards on the account page.
    /// </summary>
    public interface IAccountOrganizationsViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether the organizations are loading.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors of the last load, empty when it succeeded.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the cards, which receive the card of a created organization without a new request.
        /// </summary>
        ISourceList<OrganizationCardViewModel> Organizations { get; }

        /// <summary>
        /// Gets the dialog that creates an organization, which any account can do.
        /// </summary>
        ICreateOrganizationDialogViewModel CreateOrganization { get; }

        /// <summary>
        /// Gets a value indicating whether an organization can be created now, which waits for the list that receives its card.
        /// </summary>
        bool CanCreateOrganization { get; }

        /// <summary>
        /// Gets the cards bound to the view, in the order of the service; the view sorts them by name.
        /// </summary>
        ReadOnlyObservableCollection<OrganizationCardViewModel> Rows { get; }
    }
}
