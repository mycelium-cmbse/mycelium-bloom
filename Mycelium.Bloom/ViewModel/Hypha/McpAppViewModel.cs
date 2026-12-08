// ------------------------------------------------------------------------------------------------
// <copyright file="McpAppViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Hypha
{
    using System.Text.Json;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;

    using Mycelium.Bloom.Core.Hypha;

    using ReactiveUI;

    /// <summary>
    /// Owns one MCP App of the Hypha conversation: reads its page from Fabric, relays the tool calls it makes and gives Hypha what
    /// it has for the language model.
    /// </summary>
    public sealed class McpAppViewModel : ReactiveObject, IMcpAppViewModel
    {
        /// <summary>The message shown in place of an app that the browser cannot show.</summary>
        public const string DisplayFailureMessage = "Bloom cannot show this app.";

        /// <summary>The client that reads the app and calls its tools.</summary>
        private readonly IFabricAppClient client;

        /// <summary>The conversation that shows the app.</summary>
        private readonly IHyphaPanelViewModel conversation;

        /// <summary>The logger of the failures of the app: in the browser, or in the answer to its messages.</summary>
        private readonly ILogger<McpAppViewModel> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="McpAppViewModel" /> class.
        /// </summary>
        /// <param name="app">The app, as the tool of Fabric gave it.</param>
        /// <param name="client">The client that reads the app and calls its tools.</param>
        /// <param name="conversation">The conversation that shows the app.</param>
        /// <param name="logger">The logger of the failures of the app: in the browser, or in the answer to its messages.</param>
        public McpAppViewModel(HyphaApp app, IFabricAppClient client, IHyphaPanelViewModel conversation, ILogger<McpAppViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(conversation);
            ArgumentNullException.ThrowIfNull(logger);

            this.App = app;
            this.client = client;
            this.conversation = conversation;
            this.logger = logger;
        }

        /// <inheritdoc />
        public HyphaApp App { get; }

        /// <inheritdoc />
        public string Problem
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public async Task<string> ReadAppAsync(CancellationToken cancellationToken)
        {
            var page = await this.client.ReadAppAsync(this.App.ResourceUri, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (page.IsError)
            {
                this.Problem = page.FirstError.Description;
                return null;
            }

            return page.Value;
        }

        /// <inheritdoc />
        public async Task<JsonElement> CallToolAsync(string toolName, IDictionary<string, JsonElement> arguments, CancellationToken cancellationToken)
        {
            var result = await this.client.CallToolAsync(toolName, arguments, cancellationToken);

            return result.Match(value => value, errors => CreateFailure(errors[0].Description));
        }

        /// <inheritdoc />
        public void UpdateContext(string text)
        {
            this.conversation.SetAppContext(this.App, text);
        }

        /// <inheritdoc />
        public void SendMessage(string message)
        {
            _ = this.AnswerMessageAsync(message);
        }

        /// <inheritdoc />
        public void ReportDisplayFailure(Exception exception)
        {
            this.logger.LogError(exception, "The browser could not show the app {ResourceUri}", this.App.ResourceUri);
            this.Problem = DisplayFailureMessage;
        }

        /// <summary>
        /// Waits for the answer to a message of the app, so that a failure is logged instead of lost: the app has already been
        /// told that its message is sent.
        /// </summary>
        /// <param name="message">The message of the app.</param>
        /// <returns>The answer, which never fails.</returns>
        private async Task AnswerMessageAsync(string message)
        {
            try
            {
                await this.conversation.SendAppMessageAsync(message);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                this.logger.LogError(exception, "Hypha could not answer the message of the app {ResourceUri}", this.App.ResourceUri);
            }
        }

        /// <summary>
        /// Creates the MCP result of a call that failed before the tool.
        /// </summary>
        /// <param name="message">The message that the app shows.</param>
        /// <returns>The failed result.</returns>
        private static JsonElement CreateFailure(string message)
        {
            var failure = new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = message }] };

            return JsonSerializer.SerializeToElement(failure, McpJsonUtilities.DefaultOptions);
        }
    }
}
