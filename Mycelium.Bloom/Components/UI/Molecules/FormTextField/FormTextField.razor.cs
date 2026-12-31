// ------------------------------------------------------------------------------------------------
// <copyright file="FormTextField.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.FormTextField
{
    using ErrorOr;

    using Microsoft.AspNetCore.Components;

    /// <summary>
    /// Shows a labelled text input of a form dialog, on one line or on several, with its help text and the error of its field
    /// read from the ViewModel, both announced to assistive technologies.
    /// </summary>
    public sealed partial class FormTextField
    {
        /// <summary>
        /// Gets or sets the text of the input.
        /// </summary>
        [Parameter]
        public string Value { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the callback invoked as the text changes.
        /// </summary>
        [Parameter]
        public EventCallback<string> ValueChanged { get; set; }

        /// <summary>
        /// Gets or sets the hint shown while the input is empty.
        /// </summary>
        [Parameter]
        public string Placeholder { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the number of lines of a text area, or zero for an input on one line.
        /// </summary>
        [Parameter]
        public int Rows { get; set; }

        /// <summary>
        /// Gets or sets the text shown inside the input on one line, before what is typed, such as the start of an address.
        /// </summary>
        [Parameter]
        public string Prefix { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the error of the field, or <see langword="null" /> when it has none.
        /// </summary>
        [Parameter]
        public Error? Error { get; set; }

        /// <summary>
        /// Gets the identifier of the prefix.
        /// </summary>
        private string PrefixId => $"{this.FieldId}-prefix";

        /// <summary>
        /// Gets the identifiers of what describes the input on one line: its prefix, then its help text and its error.
        /// </summary>
        private string InputDescribedBy => string.IsNullOrEmpty(this.Prefix) ? this.DescribedBy : $"{this.PrefixId} {this.DescribedBy}".TrimEnd();

        /// <summary>
        /// Shows the description of the error of the field as its message.
        /// </summary>
        protected override void OnParametersSet()
        {
            this.ErrorText = this.Error?.Description ?? string.Empty;
        }
    }
}
