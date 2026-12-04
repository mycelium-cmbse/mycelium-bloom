// ------------------------------------------------------------------------------------------------
// <copyright file="McpAppFrame.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.McpAppFrame
{
    using System.Text.Json;

    using Microsoft.AspNetCore.Components;
    using Microsoft.JSInterop;

    using ModelContextProtocol;
    using ModelContextProtocol.Protocol;

    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.Core.Hypha;

    /// <summary>
    /// Shows an MCP App of Fabric in an isolated frame, as high as its content, and relays the calls of tools it makes.
    /// </summary>
    public sealed partial class McpAppFrame : BloomComponentBase, IAsyncDisposable
    {
        /// <summary>
        /// The most that an app can send at once, in bytes: far more than the longest extraction of requirements.
        /// </summary>
        private const long MaximumMessageSize = 10 * 1024 * 1024;

        /// <summary>
        /// Cancels the requests to Fabric when the app leaves the page.
        /// </summary>
        private readonly CancellationTokenSource lifetime = new();

        /// <summary>
        /// The isolated frame of the app.
        /// </summary>
        private ElementReference frame;

        /// <summary>
        /// The browser module that talks with the app.
        /// </summary>
        private IJSObjectReference module;

        /// <summary>
        /// The app shown by the browser module.
        /// </summary>
        private IJSObjectReference shownApp;

        /// <summary>
        /// The reference through which the browser module calls this component.
        /// </summary>
        private DotNetObjectReference<McpAppFrame> selfReference;

        /// <summary>
        /// Why the app cannot be shown, or <see langword="null" />.
        /// </summary>
        private string problem;

        /// <summary>
        /// Gets or sets the app to show, the same for the lifetime of this component.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public HyphaApp App { get; set; }

        /// <summary>
        /// Gets or sets the callback that receives the text the app has for the language model, which replaces its previous one.
        /// </summary>
        [Parameter]
        public EventCallback<string> ContextChanged { get; set; }

        /// <summary>
        /// Gets or sets the client that reads the app and calls its tools.
        /// </summary>
        [Inject]
        private IFabricAppClient AppClient { get; set; }

        /// <summary>
        /// Gets or sets the JavaScript runtime.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>
        /// Gets or sets the logger of the apps that the browser cannot show.
        /// </summary>
        [Inject]
        private ILogger<McpAppFrame> Logger { get; set; }

        /// <summary>
        /// Calls a tool of Fabric for the app.
        /// </summary>
        /// <param name="toolName">The name of the tool.</param>
        /// <param name="arguments">The arguments of the call, as a JSON object.</param>
        /// <returns>The MCP result of the tool; a call that Fabric cannot answer gives a failed result, which the app explains.</returns>
        [JSInvokable]
        public async Task<JsonElement> CallToolAsync(string toolName, IJSStreamReference arguments)
        {
            await using var stream = await arguments.OpenReadStreamAsync(MaximumMessageSize, this.lifetime.Token);
            var values = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(stream, cancellationToken: this.lifetime.Token);
            var result = await this.AppClient.CallToolAsync(toolName, values, this.lifetime.Token);

            return result.Match(value => value, errors => CreateFailure(errors[0].Description));
        }

        /// <summary>
        /// Receives the text that the app has for the language model.
        /// </summary>
        /// <param name="text">The text, in UTF-8.</param>
        /// <returns>The callback of the composition.</returns>
        [JSInvokable]
        public async Task UpdateContextAsync(IJSStreamReference text)
        {
            await using var stream = await text.OpenReadStreamAsync(MaximumMessageSize, this.lifetime.Token);
            using var reader = new StreamReader(stream);
            var context = await reader.ReadToEndAsync(this.lifetime.Token);

            await this.InvokeAsync(() => this.ContextChanged.InvokeAsync(context));
        }

        /// <summary>
        /// Releases the app shown in the browser and stops its requests.
        /// </summary>
        /// <returns>The release operation.</returns>
        public async ValueTask DisposeAsync()
        {
            await this.lifetime.CancelAsync();
            this.lifetime.Dispose();

            try
            {
                await this.ReleaseAppAsync();
            }
            catch (JSDisconnectedException)
            {
                // The browser has left: it has released the app itself.
            }
        }

        /// <summary>
        /// Reads the page of the app, then shows it.
        /// </summary>
        /// <param name="firstRender">Whether the frame has just been rendered.</param>
        /// <returns>The read and the first exchange with the browser.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender)
            {
                return;
            }

            try
            {
                await this.ShowAppAsync();
            }
            catch (Exception exception) when (exception is OperationCanceledException or JSDisconnectedException)
            {
                // The app left the page before it was shown.
            }
            catch (JSException exception)
            {
                this.Logger.LogError(exception, "The browser could not show the app {ResourceUri}", this.App.ResourceUri);
                this.ShowProblem("Bloom cannot show this app.");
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

        /// <summary>
        /// Reads the page of the app from Fabric and gives it to the browser with the result of its tool.
        /// </summary>
        /// <returns>The read and the first exchange with the browser.</returns>
        private async Task ShowAppAsync()
        {
            var page = await this.AppClient.ReadAppAsync(this.App.ResourceUri, this.lifetime.Token);

            if (this.lifetime.IsCancellationRequested)
            {
                return;
            }

            if (page.IsError)
            {
                this.ShowProblem(page.FirstError.Description);
                return;
            }

            this.module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Molecules/McpAppFrame/McpAppFrame.razor.js");
            this.selfReference = DotNetObjectReference.Create(this);
            this.shownApp = await this.module.InvokeAsync<IJSObjectReference>("showApp", this.frame, page.Value, this.App.ToolInput, this.App.ToolResult, this.selfReference);

            if (this.lifetime.IsCancellationRequested)
            {
                await this.ReleaseAppAsync();
            }
        }

        /// <summary>
        /// Releases what the browser holds for the app.
        /// </summary>
        /// <returns>The release operation.</returns>
        private async Task ReleaseAppAsync()
        {
            this.selfReference?.Dispose();

            if (this.shownApp is not null)
            {
                await this.shownApp.InvokeVoidAsync("dispose", CancellationToken.None);
                await this.shownApp.DisposeAsync();
            }

            if (this.module is not null)
            {
                await this.module.DisposeAsync();
            }
        }

        /// <summary>
        /// Shows a message in place of the app.
        /// </summary>
        /// <param name="message">The message for the user.</param>
        private void ShowProblem(string message)
        {
            this.problem = message;
            this.StateHasChanged();
        }
    }
}
