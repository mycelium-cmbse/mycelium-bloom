// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogComponentBase.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Common
{
    using System.Reactive.Linq;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.ViewModel;

    /// <summary>
    /// Binds a dialog view to any form dialog ViewModel, so that the form dialog and the confirmation dialog share one way to
    /// forward a close request and a submit to the commands of the ViewModel, which decide whether they run.
    /// </summary>
    public abstract class FormDialogComponentBase : BloomReactiveComponentBase<IFormDialogViewModel>
    {
        /// <summary>
        /// Gets or sets the title of the dialog.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the body of the dialog: the fields of a form, or what a confirmation shows above its error.
        /// </summary>
        [Parameter]
        public RenderFragment ChildContent { get; set; }

        /// <summary>
        /// Closes the dialog when it asks to close, through the command that keeps it open while a request runs.
        /// </summary>
        /// <param name="isOpen">The open state that the dialog asks for.</param>
        /// <returns>A task that completes when the dialog is closed or kept.</returns>
        protected async Task HandleOpenChangedAsync(bool isOpen)
        {
            if (!isOpen)
            {
                await this.ViewModel.CloseCommand.Execute();
            }
        }

        /// <summary>
        /// Sends the request; the dialog closes itself once the request is accepted.
        /// </summary>
        /// <returns>A task that completes when the answer is shown.</returns>
        protected async Task SubmitAsync()
        {
            await this.ViewModel.SubmitCommand.Execute();
        }
    }
}
