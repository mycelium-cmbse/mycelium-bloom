// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaPanel.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Organisms.HyphaPanel
{
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.Logging;
    using Microsoft.JSInterop;

    using Mycelium.Bloom.Components.UI.Common;
    using Mycelium.Bloom.ViewModel.Hypha;

    /// <summary>
    /// Shows the conversation with Hypha, the assistant of Fabric, in the right panel of the workspace. The conversation is the
    /// injected ViewModel of the circuit, which owns its lifetime. The transcript shows each answer from its start.
    /// </summary>
    /// <remarks>
    /// Synchronous disposal is inherited from ReactiveInjectableComponentBase; DisposeAsync calls it, then releases the browser
    /// module that follows the answers.
    /// </remarks>
    public sealed partial class HyphaPanel : BloomReactiveInjectableComponentBase<IHyphaPanelViewModel>, IAsyncDisposable
    {
        /// <summary>
        /// The stable identifier of the panel heading.
        /// </summary>
        private readonly string headingId = $"mb-hypha-panel-title-{Guid.CreateVersion7():N}";

        /// <summary>
        /// Whether the panel was shown at the last render.
        /// </summary>
        private bool wasShown;

        /// <summary>
        /// Whether the panel has left the page, so that a follow started afterwards is released at once.
        /// </summary>
        private bool isDisposed;

        /// <summary>
        /// The scrolling transcript of the conversation.
        /// </summary>
        private ElementReference transcript;

        /// <summary>
        /// The browser module that follows the answers in the transcript.
        /// </summary>
        private IJSObjectReference module;

        /// <summary>
        /// What follows the answers in the browser: the transcript scrolls with an answer until its start reaches the top.
        /// </summary>
        private IJSObjectReference answerFollow;

        /// <summary>
        /// Gets or sets a value indicating whether the panel is hidden: its apps keep their state until it is shown again.
        /// </summary>
        [Parameter]
        public bool IsHidden { get; set; }

        /// <summary>
        /// Gets or sets the composition-owned close action.
        /// </summary>
        [Parameter]
        public EventCallback CloseRequested { get; set; }

        /// <summary>
        /// Gets or sets the logger of the follows of the answers that the browser refuses.
        /// </summary>
        [Inject]
        private ILogger<HyphaPanel> Logger { get; set; }

        /// <summary>
        /// Gets or sets the JavaScript runtime.
        /// </summary>
        [Inject]
        private IJSRuntime JsRuntime { get; set; }

        /// <summary>
        /// Releases the follow of the answers in the browser.
        /// </summary>
        /// <returns>The release operation.</returns>
        public async ValueTask DisposeAsync()
        {
            this.isDisposed = true;
            this.Dispose();

            try
            {
                await this.ReleaseFollowAsync();
            }
            catch (JSDisconnectedException)
            {
                // The browser has left: it has released the follow itself.
            }
        }

        /// <summary>
        /// Describes a reasoning row in one line, shown while its text stays folded.
        /// </summary>
        /// <param name="item">The reasoning row.</param>
        /// <returns>"Thinking…" while the model reasons, "Thought for 6 seconds" once it is done, "Thought" when read back.</returns>
        private static string GetReasoningLabel(HyphaChatItem item)
        {
            if (!item.IsDone)
            {
                return "Thinking…";
            }

            if (item.Duration is not { } duration)
            {
                return "Thought";
            }

            var seconds = (int)Math.Max(1, Math.Round(duration.TotalSeconds));

            return $"Thought for {"second".ToQuantity(seconds)}";
        }

        /// <summary>Opens the conversation each time the panel is shown; it is read back from Fabric only once.</summary>
        /// <returns>The read operation, when the panel has just been shown.</returns>
        protected override Task OnParametersSetAsync()
        {
            var isOpening = !this.IsHidden && !this.wasShown;
            this.wasShown = !this.IsHidden;

            return isOpening ? this.ViewModel.OpenAsync() : Task.CompletedTask;
        }

        /// <summary>
        /// Starts the follow of the answers once the transcript is rendered. A follow that the browser cannot start leaves the
        /// conversation as it is: only its scrolling is lost.
        /// </summary>
        /// <param name="firstRender">Whether the transcript has just been rendered.</param>
        /// <returns>The start of the follow.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (!firstRender)
            {
                return;
            }

            try
            {
                this.module = await this.JsRuntime.InvokeAsync<IJSObjectReference>("import", "./Components/UI/Organisms/HyphaPanel/HyphaPanel.razor.js");
                this.answerFollow = await this.module.InvokeAsync<IJSObjectReference>("followAnswers", this.transcript);

                if (this.isDisposed)
                {
                    await this.ReleaseFollowAsync();
                }
            }
            catch (Exception exception) when (exception is OperationCanceledException or JSDisconnectedException)
            {
                // The panel left the page before the follow started.
            }
            catch (JSException exception)
            {
                this.Logger.LogWarning(exception, "The transcript of Hypha cannot follow the answers");
            }
        }

        /// <summary>Sends the typed question, or queues it while Hypha is answering.</summary>
        /// <returns>The answer.</returns>
        private Task SendAsync()
        {
            return this.ViewModel.SendAsync();
        }

        /// <summary>Sends the question on Enter; a key that composes a character (an input method) sends nothing.</summary>
        /// <param name="arguments">The key pressed in the question field.</param>
        /// <returns>The answer, or a completed task for other keys.</returns>
        private Task HandleKeyDownAsync(KeyboardEventArgs arguments)
        {
            return arguments.Key == "Enter" && !arguments.IsComposing ? this.ViewModel.SendAsync() : Task.CompletedTask;
        }

        /// <summary>Stops the current answer and sends the queued question.</summary>
        private void SendNow()
        {
            this.ViewModel.SendNow();
        }

        /// <summary>Stops the current answer.</summary>
        private void Stop()
        {
            this.ViewModel.Stop();
        }

        /// <summary>
        /// Releases what the browser holds for the follow of the answers.
        /// </summary>
        /// <returns>The release operation.</returns>
        private async Task ReleaseFollowAsync()
        {
            if (this.answerFollow is { } follow)
            {
                this.answerFollow = null;
                await follow.InvokeVoidAsync("dispose");
                await follow.DisposeAsync();
            }

            if (this.module is { } followModule)
            {
                this.module = null;
                await followModule.DisposeAsync();
            }
        }

        /// <summary>Captures the header close event before delegating workspace visibility.</summary>
        /// <returns>The composition callback completion.</returns>
        private Task ClosePanel()
        {
            return this.CloseRequested.InvokeAsync();
        }

        /// <summary>
        /// Gets the final CSS class list applied to the panel.
        /// </summary>
        /// <returns>The panel CSS class list.</returns>
        private string GetCssClass()
        {
            return this.BuildRootCssClass("mb-hypha-panel");
        }
    }
}
