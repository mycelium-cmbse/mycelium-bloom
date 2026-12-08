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

    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.ViewModel.Hypha;

    /// <summary>
    /// Shows an MCP App of Fabric in an isolated frame, as high as its content, and passes what the app asks to its ViewModel.
    /// </summary>
    /// <remarks>
    /// Synchronous disposal is inherited from ReactiveComponentBase; DisposeAsync calls it, then releases the app in the browser.
    /// </remarks>
    public sealed partial class McpAppFrame : BloomReactiveComponentBase<IMcpAppViewModel>, IAsyncDisposable
    {
        /// <summary>
        /// The most that an app can send to a tool at once, in bytes: far more than the longest extraction of requirements.
        /// </summary>
        private const long MaximumMessageSize = 10 * 1024 * 1024;

        /// <summary>
        /// The most that an app can give to the language model at once, as a context or a message, in bytes: about 4,000 tokens.
        /// </summary>
        private const long MaximumContextSize = 16 * 1024;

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
        /// Gets or sets the app to show, the same for the lifetime of this component.
        /// </summary>
        [Parameter]
        [EditorRequired]
        public HyphaApp App { get; set; }

        /// <summary>
        /// Gets or sets the factory of the ViewModel of an app.
        /// </summary>
        [Inject]
        private Func<HyphaApp, IMcpAppViewModel> ViewModelFactory { get; set; }

        /// <summary>
        /// Gets or sets the JavaScript runtime.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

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

            return await this.ViewModel.CallToolAsync(toolName, values, this.lifetime.Token);
        }

        /// <summary>
        /// Receives the text that the app has for the language model; a text over 16 KB is refused, and the app tells the user so.
        /// </summary>
        /// <param name="text">The text, in UTF-8.</param>
        /// <returns>The read of the text.</returns>
        [JSInvokable]
        public async Task UpdateContextAsync(IJSStreamReference text)
        {
            var context = await this.ReadTextAsync(text);

            await this.InvokeAsync(() => this.ViewModel.UpdateContext(context));
        }

        /// <summary>
        /// Receives what the app asks the language model, such as "Fix with Hypha"; a message over 16 KB is refused, and the app
        /// tells the user so. The app is told that its message is sent without waiting for the answer.
        /// </summary>
        /// <param name="text">The message, in UTF-8.</param>
        /// <returns>Whether the message is sent: an empty one is refused, so that the app does what it does with other hosts.</returns>
        [JSInvokable]
        public async Task<bool> SendMessageAsync(IJSStreamReference text)
        {
            var message = await this.ReadTextAsync(text);

            if (string.IsNullOrWhiteSpace(message))
            {
                return false;
            }

            await this.InvokeAsync(() => this.ViewModel.SendMessage(message));

            return true;
        }

        /// <summary>
        /// Releases the app shown in the browser and stops its requests.
        /// </summary>
        /// <returns>The release operation.</returns>
        public async ValueTask DisposeAsync()
        {
            this.Dispose();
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
        /// Creates the ViewModel of the app before the first render.
        /// </summary>
        protected override void OnInitialized()
        {
            this.ViewModel = this.ViewModelFactory(this.App);

            base.OnInitialized();
        }

        /// <summary>
        /// Reads the page of the app, then shows it.
        /// </summary>
        /// <param name="firstRender">Whether the frame has just been rendered.</param>
        /// <returns>The read and the first exchange with the browser.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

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
                this.ViewModel.ReportDisplayFailure(exception);
            }
        }

        /// <summary>
        /// Gives the browser the page of the app with the result of its tool.
        /// </summary>
        /// <returns>The read and the first exchange with the browser.</returns>
        private async Task ShowAppAsync()
        {
            var page = await this.ViewModel.ReadAppAsync(this.lifetime.Token);

            if (page is null)
            {
                return;
            }

            this.module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Molecules/McpAppFrame/McpAppFrame.razor.js");
            this.selfReference = DotNetObjectReference.Create(this);
            this.shownApp = await this.module.InvokeAsync<IJSObjectReference>("showApp", this.frame, page, this.App.ToolInput, this.App.ToolResult, this.selfReference);

            if (this.lifetime.IsCancellationRequested)
            {
                await this.ReleaseAppAsync();
            }
        }

        /// <summary>
        /// Reads a text that the app sends as a stream.
        /// </summary>
        /// <param name="text">The text, in UTF-8.</param>
        /// <returns>The text.</returns>
        private async Task<string> ReadTextAsync(IJSStreamReference text)
        {
            await using var stream = await text.OpenReadStreamAsync(MaximumContextSize, this.lifetime.Token);
            using var reader = new StreamReader(stream);

            return await reader.ReadToEndAsync(this.lifetime.Token);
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
    }
}
