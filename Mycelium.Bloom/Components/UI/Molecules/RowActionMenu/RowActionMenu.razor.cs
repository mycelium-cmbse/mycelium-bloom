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
    public sealed partial class RowActionMenu<TRow> : IDisposable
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
        /// The latest value of each command's own enable rule, by position, so that an entry is disabled while its command may
        /// not run, for example while another action of the list runs.
        /// </summary>
        private IList<bool> commandsAllowed = [];

        /// <summary>
        /// The entries whose commands are observed, so that a render with the same entries keeps its subscription.
        /// </summary>
        private IReadOnlyList<RowAction<TRow>> observedActions;

        /// <summary>
        /// The subscription to the enable rules of the commands of the entries.
        /// </summary>
        private IDisposable commandsSubscription;

        /// <summary>
        /// A value indicating whether the parameters are being set, during which a new enable rule needs no render of its own.
        /// </summary>
        private bool isSettingParameters;

        /// <summary>
        /// Stops observing the enable rules of the commands.
        /// </summary>
        public void Dispose()
        {
            this.commandsSubscription?.Dispose();
        }

        /// <summary>
        /// Builds the entries of the action menu from the actions received, and observes the enable rule of their commands
        /// when the entries change.
        /// </summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            if (!ReferenceEquals(this.observedActions, this.Actions))
            {
                this.observedActions = this.Actions;
                this.commandsAllowed = [];
                this.commandsSubscription?.Dispose();
                this.isSettingParameters = true;
                this.commandsSubscription = this.Actions.Select(action => action.Command.CanExecute).CombineLatest().Subscribe(this.CommandsAllowedChanged);
                this.isSettingParameters = false;
            }

            this.BuildItems();
        }

        /// <summary>
        /// Keeps the enable rules of the commands and shows them again, unless they arrive while the parameters are set, since
        /// the render that follows already shows them.
        /// </summary>
        /// <param name="allowed">The latest value of each command's enable rule, by position.</param>
        private void CommandsAllowedChanged(IList<bool> allowed)
        {
            this.commandsAllowed = allowed;

            if (!this.isSettingParameters)
            {
                this.BuildItems();
                _ = this.InvokeAsync(this.StateHasChanged);
            }
        }

        /// <summary>
        /// Builds the entries of the action menu.
        /// </summary>
        private void BuildItems()
        {
            this.items = [.. this.Actions.Select((action, index) => new ActionMenuItem
            {
                Id = index.ToString(CultureInfo.InvariantCulture),
                Label = action.Label,
                Disabled = !this.MayRun(index),
                Destructive = action.IsDestructive
            })];
        }

        /// <summary>
        /// Tells whether the entry at a position may run: the row allows it and its command may run now.
        /// </summary>
        /// <param name="index">The position of the entry.</param>
        /// <returns><see langword="true" /> when the entry may run.</returns>
        private bool MayRun(int index)
        {
            return index < this.Actions.Count && this.Actions[index].IsEnabled && index < this.commandsAllowed.Count && this.commandsAllowed[index];
        }

        /// <summary>
        /// Runs the chosen entry on the row, unless the entries changed since the menu opened or the entry may not run now,
        /// because executing a command does not check whether it may run.
        /// </summary>
        /// <param name="item">The chosen entry.</param>
        /// <returns>A task that completes when the entry has run.</returns>
        private async Task HandleItemSelectedAsync(ActionMenuItem item)
        {
            if (int.TryParse(item.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && this.MayRun(index))
            {
                await this.Actions[index].Command.Execute(this.Row);
            }
        }
    }
}
