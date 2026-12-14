// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaPanelViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Hypha
{
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Model.Enum;

    using ReactiveUI;

    /// <summary>
    /// Owns the Hypha conversation of one circuit: questions, streamed answers, tool calls, the queued question and
    /// failures.
    /// </summary>
    public sealed class HyphaPanelViewModel : ReactiveObject, IHyphaPanelViewModel
    {
        /// <summary>
        /// The project sent while the workspace address names none, so the workspace shows the sample model of Bloom.
        /// </summary>
        public const string SampleProjectId = "sample";

        /// <summary>The error row of an answer that failed in a way the client of Fabric does not turn into an error step.</summary>
        public const string AnswerFailureMessage = "Hypha could not answer.";

        /// <summary>The client of the Fabric agent.</summary>
        private readonly IHyphaClient client;

        /// <summary>The selected-element authority of the workspace.</summary>
        private readonly IElementSelectionService selection;

        /// <summary>The source of the current user until Bloom signs users in.</summary>
        private readonly IMockedDataService mockedData;

        /// <summary>The project open in the workspace.</summary>
        private readonly IWorkspaceProjectService workspaceProject;

        /// <summary>
        /// The identifier of the server project shown by Bloom, or <see langword="null" /> when Bloom shows its sample model.
        /// </summary>
        private readonly string serverProjectId;

        /// <summary>The clock that times the reasoning of the model.</summary>
        private readonly TimeProvider timeProvider;

        /// <summary>The logger of the answers that failed.</summary>
        private readonly ILogger<HyphaPanelViewModel> logger;

        /// <summary>Cancels every exchange with Fabric when the circuit ends.</summary>
        private readonly CancellationTokenSource lifetime = new();

        /// <summary>
        /// What the apps have for Hypha, sent with the next question, by the identifier of the app: each text starts with the URI
        /// of its app, and is empty when the app has nothing to say.
        /// </summary>
        private readonly Dictionary<string, string> appContexts = new(StringComparer.Ordinal);

        /// <summary>The messages of the apps waiting for the current answer, sent after the queued question without being shown.</summary>
        private readonly Queue<string> appMessages = new();

        /// <summary>The rows of the conversation.</summary>
        private IReadOnlyList<HyphaChatItem> items = [];

        /// <summary>The question being typed.</summary>
        private string draft = string.Empty;

        /// <summary>Whether Hypha is answering.</summary>
        private bool isAnswering;

        /// <summary>Whether Hypha is answering but has shown nothing new yet.</summary>
        private bool isThinking;

        /// <summary>The question waiting for the current answer.</summary>
        private string queuedQuestion;

        /// <summary>The message of an app that Hypha is answering, or null when the answer is to a question of the user.</summary>
        private string answeredAppMessage;

        /// <summary>Whether the conversation is being read back.</summary>
        private bool isLoadingHistory;

        /// <summary>The index of the answer row that receives text, or -1 when the next text starts a new row.</summary>
        private int currentAnswerIndex = -1;

        /// <summary>The index of the reasoning row that receives reasoning, or -1 when the next reasoning starts a new row.</summary>
        private int currentReasoningIndex = -1;

        /// <summary>The timestamp of the start of the current reasoning, from <see cref="timeProvider" />.</summary>
        private long reasoningStart;

        /// <summary>Stops the current answer.</summary>
        private CancellationTokenSource answerCancellation;

        /// <summary>The conversation already read back, so that reopening the panel reads nothing.</summary>
        private string loadedThreadId;

        /// <summary>The read of the conversation in progress, awaited by a question sent meanwhile.</summary>
        private Task historyLoad = Task.CompletedTask;

        /// <summary>
        /// Initializes a new instance of the <see cref="HyphaPanelViewModel" /> class.
        /// </summary>
        /// <param name="client">The client of the Fabric agent.</param>
        /// <param name="selection">The selected-element authority of the workspace.</param>
        /// <param name="mockedData">The source of the current user.</param>
        /// <param name="workspaceProject">The project open in the workspace.</param>
        /// <param name="timeProvider">The clock that times the reasoning of the model.</param>
        /// <param name="logger">The logger of the answers that failed.</param>
        public HyphaPanelViewModel(IHyphaClient client, IElementSelectionService selection, IMockedDataService mockedData,
            IWorkspaceProjectService workspaceProject, TimeProvider timeProvider, ILogger<HyphaPanelViewModel> logger)
            : this(client, selection, mockedData, workspaceProject, timeProvider, logger, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="HyphaPanelViewModel" /> class that names the server project, when one is
        /// configured, as the project of the questions.
        /// </summary>
        /// <param name="client">The client of the Fabric agent.</param>
        /// <param name="selection">The selected-element authority of the workspace.</param>
        /// <param name="mockedData">The source of the current user.</param>
        /// <param name="workspaceProject">The project open in the workspace.</param>
        /// <param name="timeProvider">The clock that times the reasoning of the model.</param>
        /// <param name="logger">The logger of the answers that failed.</param>
        /// <param name="projectModel">The model of the server project, or <see langword="null" /> when Bloom shows its sample model.</param>
        public HyphaPanelViewModel(IHyphaClient client, IElementSelectionService selection, IMockedDataService mockedData,
            IWorkspaceProjectService workspaceProject, TimeProvider timeProvider, ILogger<HyphaPanelViewModel> logger, IProjectModelService projectModel)
        {
            this.serverProjectId = projectModel is { IsServerProject: true } ? projectModel.ProjectId.ToString() : null;

            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(selection);
            ArgumentNullException.ThrowIfNull(mockedData);
            ArgumentNullException.ThrowIfNull(workspaceProject);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(logger);

            this.client = client;
            this.selection = selection;
            this.mockedData = mockedData;
            this.workspaceProject = workspaceProject;
            this.timeProvider = timeProvider;
            this.logger = logger;
        }

        /// <inheritdoc />
        public IReadOnlyList<HyphaChatItem> Items
        {
            get => this.items;
            private set => this.RaiseAndSetIfChanged(ref this.items, value);
        }

        /// <inheritdoc />
        public string Draft
        {
            get => this.draft;
            set => this.RaiseAndSetIfChanged(ref this.draft, value ?? string.Empty);
        }

        /// <inheritdoc />
        public bool IsAnswering
        {
            get => this.isAnswering;
            private set => this.RaiseAndSetIfChanged(ref this.isAnswering, value);
        }

        /// <inheritdoc />
        public bool IsThinking
        {
            get => this.isThinking;
            private set => this.RaiseAndSetIfChanged(ref this.isThinking, value);
        }

        /// <inheritdoc />
        public string QueuedQuestion
        {
            get => this.queuedQuestion;
            private set => this.RaiseAndSetIfChanged(ref this.queuedQuestion, value);
        }

        /// <inheritdoc />
        public bool IsLoadingHistory
        {
            get => this.isLoadingHistory;
            private set => this.RaiseAndSetIfChanged(ref this.isLoadingHistory, value);
        }

        /// <inheritdoc />
        public Task OpenAsync()
        {
            var threadId = this.CreateContext().ThreadId;

            // Reading back replaces the rows: not while an answer is written in them.
            if (!this.IsAnswering && !string.Equals(threadId, this.loadedThreadId, StringComparison.Ordinal))
            {
                this.loadedThreadId = threadId;
                this.historyLoad = this.LoadHistoryAsync(threadId);
            }

            return this.historyLoad;
        }

        /// <inheritdoc />
        public async Task SendAsync()
        {
            var question = this.Draft.Trim();

            if (question.Length == 0)
            {
                return;
            }

            this.Draft = string.Empty;

            if (this.IsAnswering)
            {
                this.QueuedQuestion = this.QueuedQuestion is null ? question : $"{this.QueuedQuestion}\n{question}";
                return;
            }

            await this.StartAnswerAsync(question, isFromApp: false);
        }

        /// <inheritdoc />
        public void SetAppContext(HyphaApp app, string text)
        {
            ArgumentNullException.ThrowIfNull(app);

            // Several apps can be open at once: Hypha reads which one says what.
            this.appContexts[app.Id] = string.IsNullOrWhiteSpace(text) ? string.Empty : $"{app.ResourceUri}: {text}";
        }

        /// <inheritdoc />
        public void SendAppMessage(string message)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(message);

            if (this.IsAnswering)
            {
                // The same request sent again before its answer, from a redrawn app or another card, is sent once.
                if (!string.Equals(message, this.answeredAppMessage, StringComparison.Ordinal) && !this.appMessages.Contains(message))
                {
                    this.appMessages.Enqueue(message);
                }

                return;
            }

            // The answer never fails, and the app does not wait for it: the rows show it as it comes.
            _ = this.StartAnswerAsync(message, isFromApp: true);
        }

        /// <inheritdoc />
        public void SendNow()
        {
            if (this.QueuedQuestion is not null)
            {
                this.answerCancellation?.Cancel();
            }
        }

        /// <inheritdoc />
        public void Stop()
        {
            if (this.QueuedQuestion is not null)
            {
                this.Draft = this.Draft.Length == 0 ? this.QueuedQuestion : $"{this.QueuedQuestion}\n{this.Draft}";
                this.QueuedQuestion = null;
            }

            this.appMessages.Clear();
            this.answerCancellation?.Cancel();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            this.lifetime.Cancel();
            this.lifetime.Dispose();
        }

        /// <summary>
        /// Describes a Fabric tool to the user.
        /// </summary>
        /// <param name="toolName">The name of the tool, such as <c>sum_attribute</c>.</param>
        /// <returns>A readable name, such as "Sum attribute".</returns>
        private static string GetReadableToolName(string toolName)
        {
            return string.IsNullOrWhiteSpace(toolName) ? "Fabric tool" : toolName.Humanize(LetterCasing.Sentence);
        }

        /// <summary>
        /// Creates an answer row with its HTML, converted once here so that the panel only reads it.
        /// </summary>
        /// <param name="markdown">The Markdown of the answer written so far.</param>
        /// <returns>The answer row.</returns>
        private static HyphaChatItem CreateAnswer(string markdown)
        {
            return new HyphaChatItem(HyphaChatItemKind.Answer, markdown, Html: HyphaMarkdown.ToSafeHtml(markdown));
        }

        /// <summary>
        /// Answers a first question or app message, once the conversation has been read back.
        /// </summary>
        /// <param name="text">The question of the user, or the message of an app.</param>
        /// <param name="isFromApp">Whether the text comes from an app, so that it is not shown.</param>
        /// <returns>
        /// The answer and the queued answers after it. The read of the history and each answer catch their own failures, so the
        /// task does not fault.
        /// </returns>
        private async Task StartAnswerAsync(string text, bool isFromApp)
        {
            // Answering from now on: what is sent while the history is still read waits in the queue.
            this.IsAnswering = true;
            this.answeredAppMessage = isFromApp ? text : null;

            try
            {
                await this.historyLoad;
                await this.AnswerAsync(text, isFromApp);
            }
            finally
            {
                this.IsAnswering = false;
                this.answeredAppMessage = null;
            }
        }

        /// <summary>
        /// Sends one question or app message, applies its answer, then sends what was queued meanwhile: the question of the
        /// user first, then the messages of the apps in the order they came. An answer that fails shows as an error row and is
        /// logged, and the queue goes on.
        /// </summary>
        /// <param name="text">The question of the user, or the message of an app.</param>
        /// <param name="isFromApp">Whether the text comes from an app, so that it is not shown.</param>
        /// <returns>The answer and the queued answers after it. Each answer catches its own failures, so the task does not fault.</returns>
        private async Task AnswerAsync(string text, bool isFromApp)
        {
            var next = (Text: text, IsFromApp: isFromApp);

            while (next.Text is not null && !this.lifetime.IsCancellationRequested)
            {
                await this.AnswerOneAsync(next.Text, next.IsFromApp);

                next = this.TakeQueued();
                this.answeredAppMessage = next.IsFromApp ? next.Text : null;
            }
        }

        /// <summary>
        /// Sends one question or app message and applies its answer. Reading the context, calling Hypha and reading the answer
        /// all run in the <c>try</c>: whatever fails there shows as an error row and is logged.
        /// </summary>
        /// <param name="text">The question of the user, or the message of an app.</param>
        /// <param name="isFromApp">Whether the text comes from an app, so that it is not shown.</param>
        /// <returns>The answer, which does not fault: outside the <c>try</c>, only the state of this ViewModel is read and changed.</returns>
        private async Task AnswerOneAsync(string text, bool isFromApp)
        {
            var sentAppContexts = this.appContexts.ToArray();
            HyphaContext context = null;

            if (!isFromApp)
            {
                this.Add(new HyphaChatItem(HyphaChatItemKind.Question, text));
            }

            this.currentAnswerIndex = -1;
            this.IsAnswering = true;
            this.IsThinking = true;

            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(this.lifetime.Token);
            this.answerCancellation = cancellation;

            try
            {
                context = this.CreateContext();
                this.appContexts.Clear();

                var answer = isFromApp
                    ? this.client.SendAppMessageAsync(text, context, cancellation.Token)
                    : this.client.AskAsync(text, context, cancellation.Token);

                await foreach (var update in answer.WithCancellation(cancellation.Token))
                {
                    this.Apply(update, isLive: true);

                    if (update.Kind == HyphaUpdateKind.Error)
                    {
                        this.RestoreAppContexts(sentAppContexts);
                    }
                    else
                    {
                        // Once Hypha has answered, the rows hold apps that the history does not give back.
                        this.loadedThreadId ??= context.ThreadId;
                    }
                }
            }
            catch (Exception exception)
            {
                // The client turns the failures it knows into an error step: any other one, or a context that cannot be read, must
                // not lose the queue.
                var request = isFromApp ? "message of an app" : "question of the user";
                this.logger.LogError(exception, "Hypha could not answer the {Request} in thread {ThreadId}", request, context?.ThreadId);
                this.RestoreAppContexts(sentAppContexts);
                this.Apply(HyphaUpdate.Error(AnswerFailureMessage), isLive: true);
            }
            finally
            {
                this.answerCancellation = null;
                this.CloseAnswer();
                this.IsThinking = false;
                this.IsAnswering = false;
            }
        }

        /// <summary>
        /// Takes what waits for the end of the answer: the question of the user first, then the oldest message of an app.
        /// </summary>
        /// <returns>The text to send and whether it comes from an app; no text when nothing waits.</returns>
        private (string Text, bool IsFromApp) TakeQueued()
        {
            if (this.QueuedQuestion is not null)
            {
                var question = this.QueuedQuestion;
                this.QueuedQuestion = null;

                return (question, false);
            }

            return this.appMessages.TryDequeue(out var message) ? (message, true) : (null, false);
        }

        /// <summary>
        /// Keeps for the next question what a failed one may not have told Hypha, unless the app has said something else since.
        /// </summary>
        /// <param name="sentAppContexts">What was sent with the failed question, by the identifier of the app.</param>
        private void RestoreAppContexts(IEnumerable<KeyValuePair<string, string>> sentAppContexts)
        {
            foreach (var (appId, text) in sentAppContexts)
            {
                this.appContexts.TryAdd(appId, text);
            }
        }

        /// <summary>
        /// Reads a conversation back from Fabric and shows it in place of the current rows.
        /// </summary>
        /// <param name="threadId">The conversation identifier.</param>
        /// <returns>The read operation.</returns>
        private async Task LoadHistoryAsync(string threadId)
        {
            this.IsLoadingHistory = true;

            try
            {
                var history = await this.client.GetHistoryAsync(threadId, this.lifetime.Token);

                if (history.IsError)
                {
                    this.loadedThreadId = null;
                    this.Add(new HyphaChatItem(HyphaChatItemKind.Error, history.FirstError.Description));
                    return;
                }

                this.Items = [];
                this.appContexts.Clear();
                this.currentAnswerIndex = -1;
                this.currentReasoningIndex = -1;

                foreach (var update in history.Value)
                {
                    this.Apply(update, isLive: false);
                }
            }
            catch (OperationCanceledException) when (this.lifetime.IsCancellationRequested)
            {
                // The circuit ended while the conversation was being read.
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !this.lifetime.IsCancellationRequested)
            {
                // A failed read must not block the questions that wait for it.
                this.loadedThreadId = null;
                this.Add(new HyphaChatItem(HyphaChatItemKind.Error, "Hypha could not read the conversation back from Fabric."));
            }
            finally
            {
                this.IsLoadingHistory = false;
            }
        }

        /// <summary>
        /// Applies one step of a conversation to the rows.
        /// </summary>
        /// <param name="update">The step, live or read back.</param>
        /// <param name="isLive">Whether the step comes from the answer being written, so that its reasoning is timed.</param>
        private void Apply(HyphaUpdate update, bool isLive)
        {
            switch (update.Kind)
            {
                case HyphaUpdateKind.Question:
                    this.CloseAnswer();
                    this.Add(new HyphaChatItem(HyphaChatItemKind.Question, update.Text));
                    break;
                case HyphaUpdateKind.Reasoning:
                    this.AppendReasoning(update.Text, isLive);
                    this.IsThinking = false;
                    break;
                case HyphaUpdateKind.Text:
                    this.CloseReasoning();
                    this.AppendAnswer(update.Text);
                    this.IsThinking = false;
                    break;
                case HyphaUpdateKind.ToolCallStarted:
                    this.CloseReasoning();
                    this.currentAnswerIndex = -1;
                    this.Add(new HyphaChatItem(HyphaChatItemKind.ToolCall, GetReadableToolName(update.ToolName), update.ToolCallId));
                    this.IsThinking = false;
                    break;
                case HyphaUpdateKind.ToolCallFinished:
                    this.Items = [.. this.Items.Select(item => item.Kind == HyphaChatItemKind.ToolCall && item.ToolCallId == update.ToolCallId ? item with { IsDone = true } : item)];
                    this.IsThinking = this.IsAnswering;
                    break;
                case HyphaUpdateKind.App:
                    this.currentAnswerIndex = -1;
                    this.Add(new HyphaChatItem(HyphaChatItemKind.App, string.Empty, App: update.App));
                    break;
                case HyphaUpdateKind.Finished:
                    this.CloseAnswer();
                    break;
                case HyphaUpdateKind.Error:
                    this.CloseAnswer();
                    this.Add(new HyphaChatItem(HyphaChatItemKind.Error, update.Text));
                    break;
            }
        }

        /// <summary>
        /// Appends answer text to the current answer row, or starts one.
        /// </summary>
        /// <param name="text">The text to append.</param>
        private void AppendAnswer(string text)
        {
            if (this.currentAnswerIndex < 0)
            {
                this.Add(CreateAnswer(text));
                this.currentAnswerIndex = this.Items.Count - 1;
                return;
            }

            // Only the row being written is converted again; the other rows keep their HTML.
            var rows = this.Items.ToArray();
            rows[this.currentAnswerIndex] = CreateAnswer(rows[this.currentAnswerIndex].Text + text);
            this.Items = rows;
        }

        /// <summary>
        /// Appends reasoning to the current reasoning row, or starts one below the rows already shown.
        /// </summary>
        /// <param name="text">The reasoning to append.</param>
        /// <param name="isLive">Whether the reasoning is being written, so that it stays open and is timed.</param>
        private void AppendReasoning(string text, bool isLive)
        {
            if (this.currentReasoningIndex < 0)
            {
                // Text written after this reasoning starts a new answer row below it.
                this.currentAnswerIndex = -1;
                this.reasoningStart = this.timeProvider.GetTimestamp();
                this.Add(new HyphaChatItem(HyphaChatItemKind.Reasoning, text, IsDone: !isLive));
                this.currentReasoningIndex = this.Items.Count - 1;
                return;
            }

            var rows = this.Items.ToArray();
            rows[this.currentReasoningIndex] = rows[this.currentReasoningIndex] with { Text = rows[this.currentReasoningIndex].Text + text };
            this.Items = rows;
        }

        /// <summary>
        /// Ends the current reasoning: a live one is marked as ended with its duration.
        /// </summary>
        private void CloseReasoning()
        {
            if (this.currentReasoningIndex < 0)
            {
                return;
            }

            var index = this.currentReasoningIndex;
            this.currentReasoningIndex = -1;

            if (!this.Items[index].IsDone)
            {
                var rows = this.Items.ToArray();
                rows[index] = rows[index] with { IsDone = true, Duration = this.timeProvider.GetElapsedTime(this.reasoningStart) };
                this.Items = rows;
            }
        }

        /// <summary>
        /// Ends the current answer: the next text starts a new row, and the reasoning and tool calls still open are shown as ended.
        /// </summary>
        private void CloseAnswer()
        {
            this.CloseReasoning();
            this.currentAnswerIndex = -1;

            if (this.Items.Any(item => item.Kind == HyphaChatItemKind.ToolCall && !item.IsDone))
            {
                this.Items = [.. this.Items.Select(item => item.Kind == HyphaChatItemKind.ToolCall ? item with { IsDone = true } : item)];
            }
        }

        /// <summary>
        /// Adds one row at the end of the conversation.
        /// </summary>
        /// <param name="item">The row to add.</param>
        private void Add(HyphaChatItem item)
        {
            this.Items = [.. this.Items, item];
        }

        /// <summary>
        /// Describes the project, the user and the selection sent with a question.
        /// </summary>
        /// <returns>The context of the next question.</returns>
        private HyphaContext CreateContext()
        {
            var projectId = this.serverProjectId ?? this.workspaceProject.ProjectId ?? SampleProjectId;
            var user = this.mockedData.CurrentUser;
            var element = this.selection.SelectedElement;
            var selected = element is null ? null : $"{ElementPresentation.GetDisplayName(element)} ({ElementPresentation.GetKindName(element.GetType())}, id {element.Id})";

            var appTexts = this.appContexts.Values.Where(text => text.Length > 0).ToArray();
            var appContext = appTexts.Length == 0 ? null : string.Join("\n\n", appTexts);

            return new HyphaContext(projectId, user.Id.ToString(), user.Name, selected, appContext);
        }
    }
}
