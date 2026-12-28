// ------------------------------------------------------------------------------------------------
// <copyright file="Clipboard.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.Clipboard
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.JSInterop;

    /// <summary>
    /// Writes text to the browser clipboard through its collocated module, so every screen that copies a value shares one
    /// interop boundary and one rule: a copy either succeeds or reports a failure, it never throws to the caller.
    /// </summary>
    public sealed partial class Clipboard
    {
        /// <summary>
        /// The path of the collocated browser module.
        /// </summary>
        private const string ModulePath = "./Components/UI/Molecules/Clipboard/Clipboard.razor.js";

        /// <summary>
        /// The browser module, imported on the first copy.
        /// </summary>
        private IJSObjectReference module;

        /// <summary>
        /// Gets or sets the browser interop boundary.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>
        /// Copies the text to the browser clipboard.
        /// </summary>
        /// <param name="text">The text to copy.</param>
        /// <returns>
        /// <see langword="true" /> when the browser accepted the text; <see langword="false" /> when there is nothing to copy, or
        /// when the clipboard is unavailable or refused, or the circuit is gone.
        /// </returns>
        public async Task<bool> CopyAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            try
            {
                this.module ??= await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
                return await this.module.InvokeAsync<bool>("copyText", text);
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
                return false;
            }
        }

        /// <summary>
        /// Releases the browser module.
        /// </summary>
        /// <returns>The module release.</returns>
        public async ValueTask DisposeAsync()
        {
            if (this.module is null)
            {
                return;
            }

            try
            {
                await this.module.DisposeAsync();
                this.module = null;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
                this.module = null;
            }
        }

        /// <summary>
        /// Tells whether a failure comes from the browser interop, which a copy reports as a failed copy: a script error, a
        /// circuit that is gone or not yet connected, or a call that timed out.
        /// </summary>
        /// <param name="exception">The failure.</param>
        /// <returns><see langword="true" /> when the failure comes from the interop.</returns>
        private static bool IsInteropFailure(Exception exception)
        {
            return exception is JSException or JSDisconnectedException or InvalidOperationException or OperationCanceledException;
        }
    }
}
