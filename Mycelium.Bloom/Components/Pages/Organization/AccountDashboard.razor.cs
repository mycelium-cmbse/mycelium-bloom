// ------------------------------------------------------------------------------------------------
// <copyright file="AccountDashboard.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Pages.Organization
{
    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.ViewModel.Home;

    /// <summary>
    /// Shows the Home page, on the account route: the projects of the server of the open connection. Without an open connection
    /// the page renders nothing and goes back to the start page.
    /// </summary>
    public sealed partial class AccountDashboard
    {
        /// <summary>
        /// The number of projects on one page of the table.
        /// </summary>
        private const int PageSize = 25;

        /// <summary>
        /// The route of the start page, which opens a connection.
        /// </summary>
        private const string StartRoute = "/";

        /// <summary>
        /// Gets or sets the factory that creates the state of the page owned by this page instance.
        /// </summary>
        [Inject]
        private Func<IHomeViewModel> ViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the navigation manager that goes back to the start page.
        /// </summary>
        [Inject]
        private NavigationManager NavigationManager { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates the organizations of the account, owned by this page instance.
        /// </summary>
        [Inject]
        private Func<IAccountOrganizationsViewModel> OrganizationsFactory { get; set; }

        /// <summary>
        /// Gets the organizations of the account, created only with an open connection.
        /// </summary>
        private IAccountOrganizationsViewModel Organizations { get; set; }

        /// <summary>
        /// Creates the state of the page with the projects of the open connection and the organizations of the account, or goes
        /// back to the start page without a connection.
        /// </summary>
        protected override void OnInitialized()
        {
            this.ViewModel = this.ViewModelFactory();
            base.OnInitialized();

            if (!this.ViewModel.IsConnected)
            {
                this.NavigationManager.NavigateTo(StartRoute, replace: true);
                return;
            }

            this.Organizations = this.OrganizationsFactory();
        }

        /// <summary>
        /// Releases the state of the page.
        /// </summary>
        /// <param name="disposing">Whether the call comes from <see cref="IDisposable.Dispose" />.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.ViewModel?.Dispose();
                this.Organizations?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
