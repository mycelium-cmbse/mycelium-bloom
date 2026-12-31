// ------------------------------------------------------------------------------------------------
// <copyright file="AccountOrganizationsList.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.AccountOrganizationsList
{
    using System.Reactive.Linq;

    /// <summary>
    /// Shows the organizations of the account as cards. It sorts the cards itself, because the ViewModel holds the list in the
    /// order of the service for any client, and a card added later must still take its place.
    /// </summary>
    public sealed partial class AccountOrganizationsList
    {
        /// <summary>
        /// Gets the cards sorted by name, upper and lower case alike, then letter by letter so that the order never changes.
        /// </summary>
        private IEnumerable<OrganizationCardViewModel> SortedCards => this.ViewModel.Rows.OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase).ThenBy(card => card.Name, StringComparer.Ordinal);

        /// <summary>
        /// Opens the dialog that creates an organization when Create organization is clicked.
        /// </summary>
        /// <returns>A task that completes when the dialog is open.</returns>
        private async Task HandleCreateClickedAsync()
        {
            await this.ViewModel.CreateOrganization.OpenCommand.Execute();
        }
    }
}
