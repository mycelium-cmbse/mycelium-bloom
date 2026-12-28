// ------------------------------------------------------------------------------------------------
// <copyright file="RowActionMenu.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.RowActionMenu
{
    using System.Globalization;
    using System.Reactive.Linq;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel;

    /// <summary>
    /// Shows the action menu of a table row from the entries that the row ViewModel exposes, and runs the chosen entry on the
    /// row, so that adding an entry never means copying markup into a view.
    /// </summary>
    /// <typeparam name="TRow">The type of the row.</typeparam>
    public sealed partial class RowActionMenu<TRow>
    {
        /// <summary>
        /// Gets or sets the row that the entries act on.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public TRow Row { get; set; }

        /// <summary>
        /// Gets or sets the entries of the menu.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<RowAction<TRow>> Actions { get; set; } = [];

        /// <summary>
        /// Gets or sets the accessible name of the trigger, which names the row, such as "Actions for Orbital Systems".
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string TriggerAriaLabel { get; set; }

        /// <summary>
        /// The entries in the shape of the action menu, identified by their position, built once per change of the parameters.
        /// </summary>
        private IReadOnlyList<ActionMenuItem> items = [];

        /// <summary>
        /// Builds the entries of the action menu from the actions received.
        /// </summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            this.items = [.. this.Actions.Select((action, index) => new ActionMenuItem
            {
                Id = index.ToString(CultureInfo.InvariantCulture),
                Label = action.Label,
                Disabled = !action.IsEnabled,
                Destructive = action.IsDestructive
            })];
        }

        /// <summary>
        /// Runs the chosen entry on the row, unless the entries changed since the menu opened or the entry is disabled, because
        /// executing a command does not check whether it may run.
        /// </summary>
        /// <param name="item">The chosen entry.</param>
        /// <returns>A task that completes when the entry has run.</returns>
        private async Task HandleItemSelectedAsync(ActionMenuItem item)
        {
            if (int.TryParse(item.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < this.Actions.Count && this.Actions[index] is { IsEnabled: true } action)
            {
                await action.Command.Execute(this.Row);
            }
        }
    }
}
