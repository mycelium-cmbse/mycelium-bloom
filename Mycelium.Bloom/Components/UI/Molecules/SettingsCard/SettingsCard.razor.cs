// ------------------------------------------------------------------------------------------------
// <copyright file="SettingsCard.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.SettingsCard
{
    using ErrorOr;

    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Frames one group of settings: its title, what it applies to, its controls and the error of its last save.
    /// </summary>
    public sealed partial class SettingsCard
    {
        /// <summary>
        /// Gets or sets the identifier of the title, which names the section.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string TitleId { get; set; }

        /// <summary>
        /// Gets or sets the title.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public string Title { get; set; }

        /// <summary>
        /// Gets or sets the sentence under the title. Nothing is shown when it is empty.
        /// </summary>
        [Parameter]
        public string Description { get; set; }

        /// <summary>
        /// Gets or sets the errors of the last save, of which the first is shown.
        /// </summary>
        [Parameter]
        public IReadOnlyList<Error> Errors { get; set; } = [];

        /// <summary>
        /// Gets or sets the controls.
        /// </summary>
        [Parameter]
        public RenderFragment ChildContent { get; set; }
    }
}
