// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDefaults.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.ProjectDefaults
{
    using System.Reactive.Linq;

    using BlazorBlueprint.Primitives;
    using BlazorBlueprint.Primitives.Services;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Shows the defaults that an organization gives to its new projects, with the buttons that save or cancel their changes.
    /// </summary>
    public sealed partial class ProjectDefaults
    {
        /// <summary>
        /// The three behaviours that the Systems Modeling API recommends for deleting a project (clause 7.2.1).
        /// </summary>
        private static readonly SelectOption<ProjectDeletionPolicy>[] DeletionPolicyOptions = [.. Enum.GetValues<ProjectDeletionPolicy>().Select(policy => new SelectOption<ProjectDeletionPolicy>(policy, policy.Label))];

        /// <summary>
        /// The group of the two buttons, which takes the focus after a save because the save button is then disabled.
        /// </summary>
        private ElementReference actions;

        /// <summary>
        /// Gets or sets the Blueprint service that gives the focus to an element.
        /// </summary>
        [Inject]
        private IFocusManager FocusManager { get; set; }

        /// <summary>
        /// Saves the changed values, then keeps the focus of a keyboard user in the card.
        /// </summary>
        /// <returns>A task that completes when the save ended.</returns>
        private async Task HandleSaveClickedAsync()
        {
            await this.ViewModel.SaveCommand.Execute();
            await this.FocusManager.RestoreFocus(this.actions);
        }

        /// <summary>
        /// Shows the saved values again.
        /// </summary>
        /// <returns>A task that completes when the values are shown.</returns>
        private async Task HandleCancelClickedAsync()
        {
            await this.ViewModel.CancelCommand.Execute();
        }
    }
}
