// ------------------------------------------------------------------------------------------------
// <copyright file="ServerConnection.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.Pages
{
    using System.Reactive.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.ViewModel.Session;

    /// <summary>
    /// Shows the start page, where the user names the model server to work with. Once the address is accepted, the page loads
    /// the Home page of that server, whose gate opens the connection; it leaves for the Home page at once when the circuit
    /// already holds a connection.
    /// </summary>
    public sealed partial class ServerConnection
    {
        /// <summary>
        /// The name of the query parameter that carries the server segment of a page whose server could not be opened.
        /// </summary>
        public const string ServerQuery = "server";

        /// <summary>
        /// The id of the address field, which its label points to.
        /// </summary>
        private const string AddressInputId = "server-address";

        /// <summary>
        /// The id of the refusal shown under the address field, which the field points to.
        /// </summary>
        private const string AddressErrorId = "server-address-error";

        /// <summary>
        /// The address field, which takes the focus back when its value is refused.
        /// </summary>
        private BbInput addressInput;

        /// <summary>
        /// Gets or sets the server segment of a page whose server could not be opened, which the page fills in and reports as
        /// unreachable.
        /// </summary>
        [SupplyParameterFromQuery(Name = ServerQuery)]
        public string Server { get; set; }

        /// <summary>
        /// Gets or sets the project of a workspace that sent the user here for a connection, which the page opens again once the
        /// connection is open. Only an identifier is read from it, never an address, so that a link cannot send the user
        /// to another site.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.ReturnProjectParameter)]
        public string ReturnProject { get; set; }

        /// <summary>
        /// Gets or sets the slug of the organization that the returning project was opened from, which the workspace names again
        /// once the connection is open. It only ever becomes an escaped query value of the workspace address.
        /// </summary>
        [SupplyParameterFromQuery(Name = WorkspaceRoutes.ReturnOrganizationParameter)]
        public string ReturnOrganization { get; set; }

        /// <summary>
        /// Gets or sets the factory that creates the state of the page owned by this page instance.
        /// </summary>
        [Inject]
        private Func<IConnectViewModel> ViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the navigation manager that opens the Home page.
        /// </summary>
        [Inject]
        private NavigationManager NavigationManager { get; set; }

        /// <summary>
        /// Creates the state of the page, leaves for the Home page at once when the circuit already holds a connection, and
        /// otherwise shows the server that a page could not open.
        /// </summary>
        protected override void OnInitialized()
        {
            this.ViewModel = this.ViewModelFactory();
            base.OnInitialized();

            if (this.ViewModel.IsConnected)
            {
                this.OpenHome();
            }
            else if (Uri.TryReadServerSegment(this.Server, out var server))
            {
                this.ViewModel.ShowUnreachable(server);
            }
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
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Accepts the typed address, then opens the Home page of that server, whose gate opens the connection, and gives the
        /// focus back to the field when the address is refused.
        /// </summary>
        /// <returns>The completion of the attempt.</returns>
        private async Task ConnectAsync()
        {
            if (await this.ViewModel.Connect.Execute().ToTask())
            {
                this.OpenHome();
            }
            else if (this.ViewModel.AddressErrors.Count > 0)
            {
                await this.addressInput.FocusAsync();
            }
        }

        /// <summary>
        /// Opens the workspace of the project that sent the user here, or else the Home page, of the accepted or connected server in
        /// place of the start page, so that Back does not return to it. The address names the server, so that a refresh opens it
        /// again; the page is loaded again when its base address changes, as the base address of a circuit is fixed.
        /// </summary>
        private void OpenHome()
        {
            var serverBase = this.ViewModel.ServerBasePath;
            var isServerBase = string.Equals(this.NavigationManager.BasePath, serverBase, StringComparison.Ordinal);
            var page = WorkspaceRoutes.GetReturnPath(this.ReturnProject, this.ReturnOrganization);

            this.NavigationManager.NavigateTo($"{serverBase}{page}", forceLoad: !isServerBase, replace: true);
        }
    }
}
