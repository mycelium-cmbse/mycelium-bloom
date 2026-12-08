// ------------------------------------------------------------------------------------------------
// <copyright file="IMcpAppViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Hypha
{
    using System.Text.Json;

    using Mycelium.Bloom.Core.Hypha;

    using ReactiveUI;

    /// <summary>
    /// Owns one MCP App of the Hypha conversation: reads its page from Fabric, relays the tool calls it makes, gives Hypha what
    /// it has for the language model and knows whether the app opens from a card.
    /// </summary>
    public interface IMcpAppViewModel : IReactiveObject
    {
        /// <summary>Gets the app, as the tool of Fabric gave it.</summary>
        HyphaApp App { get; }

        /// <summary>Gets why the app cannot be shown, or <see langword="null" />.</summary>
        string Problem { get; }

        /// <summary>
        /// Gets the title of the card that opens the app over the workspace content, or <see langword="null" /> for an app shown in
        /// the conversation.
        /// </summary>
        string FoldedTitle { get; }

        /// <summary>Reads the page of the app from Fabric.</summary>
        /// <param name="cancellationToken">Cancels the read when the app leaves the page.</param>
        /// <returns>The HTML of the app, or <see langword="null" /> when it cannot be read: <see cref="Problem" /> then says why.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the read is cancelled.</exception>
        Task<string> ReadAppAsync(CancellationToken cancellationToken);

        /// <summary>Calls a tool of Fabric for the app, without the language model.</summary>
        /// <param name="toolName">The name of the tool.</param>
        /// <param name="arguments">The arguments of the call.</param>
        /// <param name="cancellationToken">Cancels the call when the app leaves the page.</param>
        /// <returns>The MCP result of the tool; a call that Fabric cannot answer gives a failed result, which the app explains.</returns>
        Task<JsonElement> CallToolAsync(string toolName, IDictionary<string, JsonElement> arguments, CancellationToken cancellationToken);

        /// <summary>Gives Hypha the text that the app has for the language model, in place of its previous one.</summary>
        /// <param name="text">The text, sent with the next question.</param>
        void UpdateContext(string text);

        /// <summary>
        /// Sends what the app asks Hypha, such as "Fix with Hypha", without waiting for the answer: the app is told at once that
        /// its message is sent, and the conversation shows the answer as it comes.
        /// </summary>
        /// <param name="message">The message of the app.</param>
        /// <returns>Whether the message is sent: an empty one is refused, so that the app does what it does with other hosts.</returns>
        bool SendMessage(string message);

        /// <summary>Shows a message in place of an app that the browser cannot show.</summary>
        /// <param name="exception">Why the browser cannot show it.</param>
        void ReportDisplayFailure(Exception exception);

        /// <summary>
        /// Folds the app, which asks for the full screen, into a card of the conversation: the app covers the workspace content
        /// when the user opens the card, and not each time Hypha shows it.
        /// </summary>
        /// <param name="title">The title of the page of the app, which names the card.</param>
        void Fold(string title);

        /// <summary>Notes that the browser could not open or close the folded app: its card stays, and the next click tries again.</summary>
        /// <param name="change">The change that failed: open or close.</param>
        /// <param name="exception">Why the browser could not make it.</param>
        void ReportDisplayChangeFailure(string change, Exception exception);
    }
}
