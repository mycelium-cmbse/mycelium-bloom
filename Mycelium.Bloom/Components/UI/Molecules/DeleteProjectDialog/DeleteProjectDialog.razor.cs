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

    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;

    /// <summary>
    /// Shows the confirmation that deletes a project: what the deletion removes, the projects that use it and the deletion
    /// policy that applies, and the field where the user types the name of the project.
    /// </summary>
    public sealed partial class DeleteProjectDialog
    {
        /// <summary>
        /// Gets or sets the element that takes the focus back when the dialog closes, since the row that opened it may be gone.
        /// </summary>
        [Parameter]
        public ElementReference? FocusReturnTarget { get; set; }

        /// <summary>
        /// Gets the sentence that tells what the deletion removes and who loses access.
        /// </summary>
        /// <param name="impact">What the deletion removes.</param>
        /// <returns>The sentence.</returns>
        private static string ConsequenceText(ProjectDeletionImpact impact)
        {
            return $"The project, its {"branch".ToQuantity(impact.BranchCount)}, {"tag".ToQuantity(impact.TagCount)} and full version history will be permanently deleted. {"member".ToQuantity(impact.MemberCount)} will lose access.";
        }

        /// <summary>
        /// Gets the title of the notice about the projects that use the project, which says whether the deletion is blocked.
        /// </summary>
        /// <param name="impact">What the deletion removes.</param>
        /// <returns>The title.</returns>
        private static string NoticeTitle(ProjectDeletionImpact impact)
        {
            var others = "other project".ToQuantity(impact.UsingProjects.Count);

            return impact.IsBlocked ? $"Deletion blocked: used by {others}" : $"Used by {others}";
        }

        /// <summary>
        /// Gets the text of the notice: who uses the project, the deletion policy, and what follows from the verdict of the
        /// server.
        /// </summary>
        /// <param name="impact">What the deletion removes.</param>
        /// <returns>The text.</returns>
        private static string NoticeText(ProjectDeletionImpact impact)
        {
            var rule = impact.IsBlocked ? "Remove those usages before deleting it." : "The using projects keep working without the deleted elements.";

            return $"Used by {impact.UsingProjects.Humanize("and")}. Organization deletion policy: {impact.Policy.Label}. {rule}";
        }

        /// <summary>
        /// Loads again what the deletion removes.
        /// </summary>
        /// <returns>A task that completes when the load has started.</returns>
        private async Task HandleRetryClickedAsync()
        {
            await this.ViewModel.RetryCommand.Execute();
        }
    }
}
