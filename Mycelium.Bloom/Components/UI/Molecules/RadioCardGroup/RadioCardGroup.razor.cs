// ------------------------------------------------------------------------------------------------
// <copyright file="RadioCardGroup.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.RadioCardGroup
{
    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Represents a single-choice group of cards, each with a title and a short explanation, as the new project dialog
    /// shows them. It is built on the radio group of the component library.
    /// </summary>
    /// <typeparam name="TValue">The type of the chosen value.</typeparam>
    public sealed partial class RadioCardGroup<TValue>
    {
        /// <summary>
        /// Gets or sets the cards, in their order.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public IReadOnlyList<RadioCardOption<TValue>> Options { get; set; } = [];

        /// <summary>
        /// Gets or sets the chosen value.
        /// </summary>
        [Parameter]
        public TValue Value { get; set; }

        /// <summary>
        /// Gets or sets the callback that receives the value of the chosen card.
        /// </summary>
        [Parameter]
        public EventCallback<TValue> ValueChanged { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the cards are stacked, one per row, instead of side by side when the
        /// width allows.
        /// </summary>
        [Parameter]
        public bool Stacked { get; set; }

        /// <summary>
        /// Keeps the chosen value, so that the chosen card shows at once even when the host does not bind it back, and
        /// reports it.
        /// </summary>
        /// <param name="value">The value of the chosen card.</param>
        /// <returns>A task that completes when the host has received the value.</returns>
        private Task HandleValueChangedAsync(TValue value)
        {
            this.Value = value;
            return this.ValueChanged.InvokeAsync(value);
        }

        /// <summary>
        /// Gets the classes of a card: chosen, disabled, or neither.
        /// </summary>
        /// <param name="option">The card.</param>
        /// <returns>The classes of the card.</returns>
        private string GetCardCssClass(RadioCardOption<TValue> option)
        {
            var css = "mb-radio-card-group__card";

            if (EqualityComparer<TValue>.Default.Equals(option.Value, this.Value))
            {
                css += " mb-radio-card-group__card--selected";
            }

            return option.Disabled || this.Disabled ? css + " mb-radio-card-group__card--disabled" : css;
        }
    }
}
