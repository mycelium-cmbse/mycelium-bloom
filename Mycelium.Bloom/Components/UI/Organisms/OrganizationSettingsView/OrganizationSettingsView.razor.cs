// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationSettingsView.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.OrganizationSettingsView
{
    using System.Reactive.Linq;

    /// <summary>
    /// Shows the settings of an organization: a placeholder while they are read, the error with a retry, or the cards.
    /// </summary>
    public sealed partial class OrganizationSettingsView
    {
        /// <summary>
        /// Reads the settings again.
        /// </summary>
        /// <returns>A task that completes when the read has started.</returns>
        private async Task HandleRetryClickedAsync()
        {
            await this.ViewModel.RetryCommand.Execute();
        }
    }
}
