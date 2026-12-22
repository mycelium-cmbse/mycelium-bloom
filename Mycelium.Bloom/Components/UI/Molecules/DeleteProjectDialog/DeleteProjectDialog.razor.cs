// ------------------------------------------------------------------------------------------------
// <copyright file="DeleteProjectDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.DeleteProjectDialog
{
    using System.Reactive.Linq;

    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Shows the confirmation that deletes a project: what the deletion removes, the projects that use it and the name to
    /// type to confirm.
    /// </summary>
    public sealed partial class DeleteProjectDialog
    {
        /// <summary>
        /// Gets or sets the element that takes the focus back when the dialog closes, since the row that opened it is gone once
        /// the project is deleted.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }

        /// <summary>
        /// Deletes the project, or loads its impact again, when the confirmation is accepted.
        /// </summary>
        /// <returns>A task that completes when the command has run.</returns>
        private async Task HandleConfirmedAsync()
        {
            await this.ViewModel.ConfirmCommand.Execute();
        }
    }
}
