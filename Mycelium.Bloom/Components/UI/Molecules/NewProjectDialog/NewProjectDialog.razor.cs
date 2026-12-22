// ------------------------------------------------------------------------------------------------
// <copyright file="NewProjectDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.NewProjectDialog
{
    using System.Reactive.Linq;

    using Mycelium.Bloom.Components.UI.Molecules.RadioCardGroup;

    /// <summary>
    /// Shows the dialog that creates a project: its name, description, mode, branching and default branch.
    /// </summary>
    public sealed partial class NewProjectDialog
    {
        /// <summary>
        /// The only starting point offered for now, a blank project; starting from an archived project comes later.
        /// </summary>
        private static readonly SelectOption<string>[] StartFromOptions = [new("blank", "Blank project")];

        /// <summary>
        /// The two project modes, with the explanation of the design.
        /// </summary>
        private static readonly RadioCardOption<ProjectMode>[] ModeOptions =
        [
            new(ProjectMode.Regular, "Regular", "No ownership enforcement: anyone on the team can edit any element."),
            new(ProjectMode.Concurrent, "Concurrent Design", "Strict ownership + publication workflow: for real-time multi-domain sessions.")
        ];

        /// <summary>
        /// Gets the two branching choices, the organization default being named.
        /// </summary>
        private SelectOption<bool>[] BranchingOptions =>
        [
            new(true, this.ViewModel.IsBranchingDefault ? "On, from the organization default" : "On"),
            new(false, this.ViewModel.IsBranchingDefault ? "Off" : "Off, from the organization default")
        ];

        /// <summary>
        /// Creates the project when Create project is clicked.
        /// </summary>
        /// <returns>A task that completes when the result is shown.</returns>
        private async Task HandleCreateClickedAsync()
        {
            await this.ViewModel.CreateCommand.Execute();
        }
    }
}
