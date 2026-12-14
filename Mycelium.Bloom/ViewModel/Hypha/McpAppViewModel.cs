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
    using Mycelium.Bloom.Core.ModelLoading;

    using ReactiveUI;

    /// <summary>
    /// Owns one MCP App of the Hypha conversation: reads its page from Fabric, relays the tool calls it makes, gives Hypha what
    /// it has for the language model and knows whether the app opens from a card.
    /// </summary>
    public sealed class McpAppViewModel : ReactiveObject, IMcpAppViewModel
    {
        /// <summary>The message shown in place of an app that the browser cannot show.</summary>
        public const string DisplayFailureMessage = "Bloom cannot show this app.";

        /// <summary>The name of the card of a folded app whose page has no title.</summary>
        public const string UntitledApp = "the app";

        /// <summary>The client that reads the app and calls its tools.</summary>
        private readonly IFabricAppClient client;

        /// <summary>The conversation that shows the app.</summary>
        private readonly IHyphaPanelViewModel conversation;

        /// <summary>The logger of an app that the browser cannot show.</summary>
        private readonly ILogger<McpAppViewModel> logger;

        /// <summary>The model of the server project, or <see langword="null" /> when Bloom shows its sample model.</summary>
        private readonly IProjectModelService projectModel;

        /// <summary>
        /// Initializes a new instance of the <see cref="McpAppViewModel" /> class.
        /// </summary>
        /// <param name="app">The app, as the tool of Fabric gave it.</param>
        /// <param name="client">The client that reads the app and calls its tools.</param>
        /// <param name="conversation">The conversation that shows the app.</param>
        /// <param name="logger">The logger of an app that the browser cannot show.</param>
        public McpAppViewModel(HyphaApp app, IFabricAppClient client, IHyphaPanelViewModel conversation, ILogger<McpAppViewModel> logger)
            : this(app, client, conversation, logger, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="McpAppViewModel" /> class that has Bloom read the server project again
        /// after each tool call of the app, such as the approval of a batch.
        /// </summary>
        /// <param name="app">The app, as the tool of Fabric gave it.</param>
        /// <param name="client">The client that reads the app and calls its tools.</param>
        /// <param name="conversation">The conversation that shows the app.</param>
        /// <param name="logger">The logger of an app that the browser cannot show.</param>
        /// <param name="projectModel">The model of the server project, or <see langword="null" /> when Bloom shows its sample model.</param>
        public McpAppViewModel(HyphaApp app, IFabricAppClient client, IHyphaPanelViewModel conversation, ILogger<McpAppViewModel> logger, IProjectModelService projectModel)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(conversation);
            ArgumentNullException.ThrowIfNull(logger);

            this.App = app;
            this.client = client;
            this.conversation = conversation;
            this.logger = logger;
            this.projectModel = projectModel is { IsServerProject: true } ? projectModel : null;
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
        public string FoldedTitle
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

            // A tool of an app can change the project (an approved batch, imported requirements): the views follow at once,
            // without making the app wait for the reading. The check never throws.
            if (this.projectModel is not null)
            {
                _ = this.projectModel.RefreshAsync(CancellationToken.None);
            }

            return result.Match(value => value, errors => CreateFailure(errors[0].Description));
        }

        /// <inheritdoc />
        public void UpdateContext(string text)
        {
            this.conversation.SetAppContext(this.App, text);
        }

        /// <inheritdoc />
        public bool SendMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return false;
            }

            this.conversation.SendAppMessage(message);

            return true;
        }

        /// <inheritdoc />
        public void ReportDisplayFailure(Exception exception)
        {
            this.logger.LogError(exception, "The browser could not show the app {ResourceUri}", this.App.ResourceUri);
            this.Problem = DisplayFailureMessage;
        }

        /// <inheritdoc />
        public void Fold(string title)
        {
            this.FoldedTitle = string.IsNullOrWhiteSpace(title) ? UntitledApp : title;
        }

        /// <inheritdoc />
        public void ReportDisplayChangeFailure(string change, Exception exception)
        {
            this.logger.LogWarning(exception, "The browser could not {Change} the app {ResourceUri}", change, this.App.ResourceUri);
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
