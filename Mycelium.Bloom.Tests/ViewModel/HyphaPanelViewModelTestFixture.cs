// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaPanelViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Time.Testing;

    using Moq;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Hypha;
    using Mycelium.SDK.POCO;

    using SysML2.NET.Core.POCO.Root.Namespaces;

    [TestFixture]
    public sealed class HyphaPanelViewModelTestFixture
    {
        private const string FixMessage = "Fix the mass of the camera.";

        private const string RadioMessage = "Fix the power of the radio.";

        private static readonly Guid UserId = Guid.Parse("6c0d1f43-6a8e-4b6c-9a51-3b3f2b1f9a10");

        private static readonly bool[] DotsThenReasoning = [true, false];

        private static readonly string[] TwoQuestionsAnswered = ["First", "Answer", "Second", "Answer"];

        private static readonly string[] FirstQuestionOnly = ["First"];

        private static readonly string[] EachRequestOnce = ["First", "Second", FixMessage, RadioMessage];

        private static readonly HyphaApp ReviewApp = new("app-1", "ui://fabric/review-batch.html", default, default);

        private Mock<IHyphaClient> client;

        private ContextAwareService selection;

        private Mock<IWorkspaceProjectService> workspaceProject;

        private string projectId;

        private FakeTimeProvider timeProvider;

        private Mock<ILogger<HyphaPanelViewModel>> logger;

        private HyphaPanelViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.client = new Mock<IHyphaClient>(MockBehavior.Strict);
            this.client.Setup(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ErrorOr<IReadOnlyList<HyphaUpdate>>)new List<HyphaUpdate>());
            this.selection = new ContextAwareService();
            this.projectId = null;
            this.workspaceProject = new Mock<IWorkspaceProjectService>(MockBehavior.Strict);
            this.workspaceProject.SetupGet(project => project.ProjectId).Returns(() => this.projectId);

            var mockedData = new Mock<IMockedDataService>(MockBehavior.Strict);
            mockedData.SetupGet(data => data.CurrentUser).Returns(new User { Id = UserId, Name = "Demo Account" });

            this.timeProvider = new FakeTimeProvider();
            this.logger = new Mock<ILogger<HyphaPanelViewModel>>();
            this.viewModel = new HyphaPanelViewModel(this.client.Object, this.selection, mockedData.Object, this.workspaceProject.Object, this.timeProvider, this.logger.Object);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
            this.selection.Dispose();
        }

        [Test]
        public async Task VerifyAQuestionShowsTheDotsUntilTheFirstWordThenTheStreamedAnswer()
        {
            this.SetUpAnswer(Text("The dry mass "), Text("is **125.8 kg**."), Finished());
            var dots = new List<(bool IsThinking, int Rows)>();
            this.viewModel.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(IHyphaPanelViewModel.IsThinking))
                {
                    dots.Add((this.viewModel.IsThinking, this.viewModel.Items.Count));
                }
            };

            this.viewModel.Draft = "  Give me the dry mass  ";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(dots, Is.EqualTo(new[] { (true, 1), (false, 2) }), "The dots show from the question to the first word.");
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                    Answer("The dry mass is **125.8 kg**.")
                }));
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(this.viewModel.IsThinking, Is.False);
                Assert.That(this.viewModel.Draft, Is.Empty);
            }

            this.client.Verify(client => client.AskAsync("Give me the dry mass", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task VerifyAnAnswerIsConvertedToHtmlOnceAndTheEarlierAnswersKeepTheirs()
        {
            this.SetUpAnswer(Text("The dry mass "), Text("is **125.8 kg**."), Finished());
            this.viewModel.Draft = "Give me the dry mass";
            await this.viewModel.SendAsync();
            var firstAnswer = this.viewModel.Items[1];
            var firstAnswerWhileTheSecondIsWritten = new List<HyphaChatItem>();
            this.viewModel.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(IHyphaPanelViewModel.Items))
                {
                    firstAnswerWhileTheSecondIsWritten.Add(this.viewModel.Items[1]);
                }
            };

            this.SetUpAnswer(Text("The power "), Text("is **227 W**."), Finished());
            this.viewModel.Draft = "And the power?";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstAnswer.Html, Does.Contain("<strong>125.8 kg</strong>"));
                Assert.That(this.viewModel.Items[3].Html, Does.Contain("<strong>227 W</strong>"));
                Assert.That(firstAnswerWhileTheSecondIsWritten, Has.Count.GreaterThan(1));
                Assert.That(firstAnswerWhileTheSecondIsWritten, Has.All.SameAs(firstAnswer), "Writing the second answer leaves the first row as it was.");
            }
        }

        [Test]
        public async Task VerifyDangerousHtmlOfAnAnswerIsRemovedFromItsRow()
        {
            this.SetUpAnswer(Text("Done <script>alert('x')</script><img src=x onerror=alert(1)>"), Finished());

            this.viewModel.Draft = "Say hello";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items[1].Html, Does.Contain("Done"));
                Assert.That(this.viewModel.Items[1].Html, Does.Not.Contain("<script").And.Not.Contain("<img"));
            }
        }

        [Test]
        public async Task VerifyTheReasoningIsOneRowOpenUntilTheAnswerStartsThenTimed()
        {
            var reasoningWhileWritten = new List<HyphaChatItem>();
            var dots = new List<bool>();
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => this.ReasonThenAnswer(TimeSpan.FromSeconds(6.4), token));
            this.viewModel.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(IHyphaPanelViewModel.Items) && this.viewModel.Items.Count == 2)
                {
                    reasoningWhileWritten.Add(this.viewModel.Items[1]);
                }

                if (arguments.PropertyName == nameof(IHyphaPanelViewModel.IsThinking))
                {
                    dots.Add(this.viewModel.IsThinking);
                }
            };

            this.viewModel.Draft = "Give me the dry mass";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(reasoningWhileWritten.Take(2), Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants "),
                    new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants the dry mass.")
                }), "The reasoning row stays open while it is written.");
                Assert.That(dots, Is.EqualTo(DotsThenReasoning),"The dots give way to the reasoning row.");
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                    new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants the dry mass.", IsDone: true, Duration: TimeSpan.FromSeconds(6.4)),
                    Answer("125.8 kg.")
                }));
            }
        }

        [Test]
        public async Task VerifyReasoningBetweenTwoTextsSplitsTheAnswer()
        {
            this.SetUpAnswer(
                Reasoning("Find the element first."),
                Text("Let me look."),
                new HyphaUpdate(HyphaUpdateKind.ToolCallStarted, ToolCallId: "call-1", ToolName: "find_elements_by_name"),
                new HyphaUpdate(HyphaUpdateKind.ToolCallFinished, ToolCallId: "call-1", ToolName: "find_elements_by_name"),
                Text("Found it."),
                Reasoning("Now the mass."),
                Text("125.8 kg."),
                Finished());

            this.viewModel.Draft = "Give me the dry mass";
            await this.viewModel.SendAsync();

            Assert.That(this.viewModel.Items, Is.EqualTo(new[]
            {
                new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "Find the element first.", IsDone: true, Duration: TimeSpan.Zero),
                Answer("Let me look."),
                new HyphaChatItem(HyphaChatItemKind.ToolCall, "Find elements by name", "call-1", true),
                Answer("Found it."),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "Now the mass.", IsDone: true, Duration: TimeSpan.Zero),
                Answer("125.8 kg.")
            }));
        }

        [Test]
        public async Task VerifyAnAnswerStoppedWhileReasoningEndsTheReasoning()
        {
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Reasoning("The user wants"), token));

            this.viewModel.Draft = "Give me the dry mass";
            var answer = this.viewModel.SendAsync();
            this.viewModel.Stop();
            await answer;

            Assert.That(this.viewModel.Items[1], Is.EqualTo(new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants", IsDone: true, Duration: TimeSpan.Zero)));
        }

        [Test]
        public async Task VerifyTheReasoningReadBackIsFoldedWithoutDuration()
        {
            this.client.Setup(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((ErrorOr<IReadOnlyList<HyphaUpdate>>)new List<HyphaUpdate>
                {
                    new(HyphaUpdateKind.Question, "Give me the dry mass"),
                    Reasoning("The user wants the dry mass."),
                    Text("125.8 kg."),
                    Finished()
                });

            await this.viewModel.OpenAsync();

            Assert.That(this.viewModel.Items, Is.EqualTo(new[]
            {
                new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants the dry mass.", IsDone: true),
                Answer("125.8 kg.")
            }));
        }

        [Test]
        public async Task VerifyAnEmptyDraftSendsNothing()
        {
            this.viewModel.Draft = "   ";

            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.Empty);
                this.client.Verify(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyEachToolCallIsOneLineThatEndsWithItsResult()
        {
            var linesWhileRunning = new List<HyphaChatItem>();
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token,
                    new HyphaUpdate(HyphaUpdateKind.ToolCallStarted, ToolCallId: "call-1", ToolName: "sum_attribute"),
                    Text("Reading the budget."),
                    new HyphaUpdate(HyphaUpdateKind.ToolCallFinished, ToolCallId: "call-1", ToolName: "sum_attribute"),
                    Text("The dry mass is 125.8 kg."),
                    Finished()));
            this.viewModel.PropertyChanged += (_, arguments) =>
            {
                if (arguments.PropertyName == nameof(IHyphaPanelViewModel.Items) && this.viewModel.Items.Count == 2)
                {
                    linesWhileRunning.Add(this.viewModel.Items[1]);
                }
            };

            this.viewModel.Draft = "Give me the dry mass";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(linesWhileRunning.First(), Is.EqualTo(new HyphaChatItem(HyphaChatItemKind.ToolCall, "Sum attribute", "call-1")));
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                    new HyphaChatItem(HyphaChatItemKind.ToolCall, "Sum attribute", "call-1", true),
                    Answer("Reading the budget.The dry mass is 125.8 kg.")
                }));
            }
        }

        [Test]
        public async Task VerifyAnErrorIsShownAndTheNextQuestionStillGoes()
        {
            this.SetUpAnswer(HyphaUpdate.Error("Hypha cannot reach Fabric at http://localhost:5180/."));

            this.viewModel.Draft = "Give me the dry mass";
            await this.viewModel.SendAsync();
            this.viewModel.Draft = "Try again";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items.Select(item => item.Kind), Is.EqualTo(new[]
                {
                    HyphaChatItemKind.Question, HyphaChatItemKind.Error, HyphaChatItemKind.Question, HyphaChatItemKind.Error
                }));
                Assert.That(this.viewModel.Items[1].Text, Does.Contain("cannot reach Fabric"));
                Assert.That(this.viewModel.IsAnswering, Is.False);
            }

            this.client.Verify(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Test]
        public async Task VerifyAQuestionSentDuringAnAnswerWaitsThenSendNowStopsTheAnswerAndSendsIt()
        {
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Text("The first answer"), token));
            this.client.Setup(client => client.AskAsync("Second", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The second answer"), Finished()));

            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.Draft = "Second";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsAnswering, Is.True);
                Assert.That(this.viewModel.QueuedQuestion, Is.EqualTo("Second"));
                this.client.Verify(client => client.AskAsync("Second", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Never);
            }

            this.viewModel.SendNow();
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "First"),
                    Answer("The first answer"),
                    new HyphaChatItem(HyphaChatItemKind.Question, "Second"),
                    Answer("The second answer")
                }));
                Assert.That(this.viewModel.QueuedQuestion, Is.Null);
                Assert.That(this.viewModel.IsAnswering, Is.False);
            }
        }

        [Test]
        public async Task VerifyStopEndsTheAnswerAndGivesTheQueuedQuestionBack()
        {
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Text("The first answer"), token));

            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.Draft = "Second";
            await this.viewModel.SendAsync();
            this.viewModel.Stop();
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(this.viewModel.QueuedQuestion, Is.Null);
                Assert.That(this.viewModel.Draft, Is.EqualTo("Second"));
                Assert.That(this.viewModel.Items[^1],Is.EqualTo(Answer("The first answer")));
                this.client.Verify(client => client.AskAsync("Second", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyOpenReadsTheConversationBackOnce()
        {
            this.client.Setup(client => client.GetHistoryAsync($"{UserId}:sample", It.IsAny<CancellationToken>()))
                .ReturnsAsync((ErrorOr<IReadOnlyList<HyphaUpdate>>)new List<HyphaUpdate>
                {
                    new(HyphaUpdateKind.Question, "Give me the dry mass"),
                    new(HyphaUpdateKind.ToolCallStarted, ToolCallId: "call-1", ToolName: "sum_attribute"),
                    new(HyphaUpdateKind.ToolCallFinished, ToolCallId: "call-1", ToolName: "sum_attribute"),
                    Text("125.8 kg."),
                    Finished()
                });

            await this.viewModel.OpenAsync();
            await this.viewModel.OpenAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                    new HyphaChatItem(HyphaChatItemKind.ToolCall, "Sum attribute", "call-1", true),
                    Answer("125.8 kg.")
                }));
                Assert.That(this.viewModel.IsLoadingHistory, Is.False);
                this.client.Verify(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyOpenExplainsAnUnreadableConversationAndTriesAgainNextTime()
        {
            this.client.Setup(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.Unexpected("Hypha.Unreachable", "Hypha cannot reach Fabric at http://localhost:5180/."));

            await this.viewModel.OpenAsync();
            await this.viewModel.OpenAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items[0],Is.EqualTo(new HyphaChatItem(HyphaChatItemKind.Error, "Hypha cannot reach Fabric at http://localhost:5180/.")));
                this.client.Verify(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [Test]
        public async Task VerifyAQuestionSentWhileTheHistoryIsReadWaitsForTheFirstOne()
        {
            var history = new TaskCompletionSource<ErrorOr<IReadOnlyList<HyphaUpdate>>>();
            this.client.Setup(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(history.Task);
            this.SetUpAnswer(Text("Answer"), Finished());

            var open = this.viewModel.OpenAsync();
            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.Draft = "Second";
            await this.viewModel.SendAsync();

            Assert.That(this.viewModel.QueuedQuestion, Is.EqualTo("Second"));

            history.SetResult(new List<HyphaUpdate>());
            await open;
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items.Select(item => item.Text), Is.EqualTo(TwoQuestionsAnswered));
                Assert.That(this.viewModel.IsAnswering, Is.False);
            }
        }

        [Test]
        public async Task VerifyAFailedReadOfTheHistoryDoesNotBlockTheQuestions()
        {
            this.client.Setup(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new NotSupportedException("Unknown message"));
            this.SetUpAnswer(Text("Answer"), Finished());

            await this.viewModel.OpenAsync();
            this.viewModel.Draft = "First";
            await this.viewModel.SendAsync();

            Assert.That(this.viewModel.Items.Select(item => item.Kind), Is.EqualTo(new[]
            {
                HyphaChatItemKind.Error, HyphaChatItemKind.Question, HyphaChatItemKind.Answer
            }));
        }

        [Test]
        public async Task VerifyOpenKeepsTheRowsOnceHyphaHasAnsweredAfterAFailedRead()
        {
            this.client.SetupSequence(client => client.GetHistoryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(Error.Unexpected("Hypha.Unreachable", "Hypha cannot reach Fabric."))
                .ReturnsAsync((ErrorOr<IReadOnlyList<HyphaUpdate>>)new List<HyphaUpdate>());
            this.SetUpAnswer(Text("Answer"), Finished());

            await this.viewModel.OpenAsync();
            this.viewModel.Draft = "First";
            var answer = this.viewModel.SendAsync();
            await this.viewModel.OpenAsync();
            await answer;
            await this.viewModel.OpenAsync();

            Assert.That(this.viewModel.Items.Select(item => item.Kind), Is.EqualTo(new[]
            {
                HyphaChatItemKind.Error, HyphaChatItemKind.Question, HyphaChatItemKind.Answer
            }));
        }

        [Test]
        public async Task VerifyTheQuestionCarriesTheProjectTheUserAndTheSelection()
        {
            var contexts = new List<HyphaContext>();
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => contexts.Add(context))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Finished()));
            var element = new Namespace { Id = Guid.Parse("aed7ac47-7926-ea14-6637-ac50ef557797"), DeclaredName = "aocs" };

            this.viewModel.Draft = "Without selection";
            await this.viewModel.SendAsync();
            this.selection.SelectedElement = element;
            this.projectId = "kestrel-1";
            this.viewModel.Draft = "With selection";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(contexts[0].ThreadId, Is.EqualTo($"{UserId}:sample"));
                Assert.That(contexts[0].UserName, Is.EqualTo("Demo Account"));
                Assert.That(contexts[0].SelectedElement, Is.Null);
                Assert.That(contexts[1].ThreadId, Is.EqualTo($"{UserId}:kestrel-1"));
                Assert.That(contexts[1].SelectedElement, Does.StartWith("aocs (").And.EndWith("id aed7ac47-7926-ea14-6637-ac50ef557797)"));
            }
        }

        [Test]
        public async Task VerifyAQuestionNamesTheServerProjectShownByBloom()
        {
            var contexts = new List<HyphaContext>();
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => contexts.Add(context))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Finished()));
            var projectModel = new Mock<Mycelium.Bloom.Core.ModelLoading.IProjectModelService>();
            projectModel.Setup(model => model.IsServerProject).Returns(true);
            projectModel.Setup(model => model.ProjectId).Returns(Guid.Parse("0193b8a2-5f4e-7c1d-9a3b-2e6f8d4c1a70"));
            var mockedData = new Mock<IMockedDataService>();
            mockedData.SetupGet(data => data.CurrentUser).Returns(new User { Id = UserId, Name = "Demo Account" });
            using var onServer = new HyphaPanelViewModel(this.client.Object, this.selection, mockedData.Object, this.workspaceProject.Object, this.timeProvider, this.logger.Object, projectModel.Object);
            this.projectId = "aurora-orbiter";

            onServer.Draft = "Which project?";
            await onServer.SendAsync();

            Assert.That(contexts[0].ThreadId, Is.EqualTo($"{UserId}:0193b8a2-5f4e-7c1d-9a3b-2e6f8d4c1a70"));
        }

        [Test]
        public async Task VerifyTheAppOfAToolResultStaysAboveTheTextWrittenAfterIt()
        {
            var app = new HyphaApp("app-1", "ui://fabric/review-batch.html", default, default);
            this.SetUpAnswer(
                new HyphaUpdate(HyphaUpdateKind.ToolCallStarted, ToolCallId: "call-1", ToolName: "apply_changes"),
                Text("Preparing the batch."),
                new HyphaUpdate(HyphaUpdateKind.ToolCallFinished, ToolCallId: "call-1", ToolName: "apply_changes"),
                new HyphaUpdate(HyphaUpdateKind.App, App: app),
                Text("The batch waits for you."),
                Finished());

            this.viewModel.Draft = "Add a battery";
            await this.viewModel.SendAsync();

            Assert.That(this.viewModel.Items.Skip(2), Is.EqualTo(new[]
            {
                Answer("Preparing the batch."),
                new HyphaChatItem(HyphaChatItemKind.App, string.Empty, App: app),
                Answer("The batch waits for you.")
            }));
        }

        [Test]
        public async Task VerifyWhatAnAppSaysGoesWithTheNextQuestionUntilHyphaHasIt()
        {
            var contexts = new List<string>();
            var lastUpdate = HyphaUpdate.Error("Hypha cannot reach Fabric.");
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => contexts.Add(context.AppContext))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, lastUpdate));

            this.viewModel.SetAppContext(ReviewApp, "The batch waits.");
            this.viewModel.SetAppContext(ReviewApp, "The user applied the batch.");
            await this.AskAsync("Fabric is stopped");
            lastUpdate = Finished();
            await this.AskAsync("Fabric is back");
            await this.AskAsync("Next question");

            var applied = "ui://fabric/review-batch.html: The user applied the batch.";
            Assert.That(contexts, Is.EqualTo(new[] { applied, applied, null }));
        }

        [Test]
        public async Task VerifyHyphaReadsWhichAppSaysWhat()
        {
            var contexts = new List<string>();
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => contexts.Add(context.AppContext))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Finished()));
            var tradeOffApp = new HyphaApp("app-2", "ui://fabric/trade-off.html", default, default);

            this.viewModel.SetAppContext(ReviewApp, "The user applied the batch.");
            this.viewModel.SetAppContext(tradeOffApp, "The user chose option B.\nMass: 120 kg.");
            await this.AskAsync("What now?");
            this.viewModel.SetAppContext(ReviewApp, "The user rejected the batch.");
            this.viewModel.SetAppContext(ReviewApp, " ");
            await this.AskAsync("And now?");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(contexts[0], Is.EqualTo("ui://fabric/review-batch.html: The user applied the batch.\n\nui://fabric/trade-off.html: The user chose option B.\nMass: 120 kg."));
                Assert.That(contexts[1], Is.Null, "An app that has nothing more to say sends nothing.");
                Assert.That(() => this.viewModel.SetAppContext(null, "text"), Throws.ArgumentNullException);
            }
        }

        [Test]
        public void VerifyAMessageOfAnAppGoesAtOnceAndOnlyItsAnswerShows()
        {
            // An answer that Fabric gives at once is applied before the message call returns.
            this.client.Setup(client => client.SendAppMessageAsync(FixMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns(new[] { Text("The batch waits for you."), Finished() }.ToAsyncEnumerable());

            this.viewModel.SendAppMessage(FixMessage);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.EqualTo(new[] { Answer("The batch waits for you.") }));
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(() => this.viewModel.SendAppMessage(" "), Throws.ArgumentException);
                this.client.Verify(client => client.SendAppMessageAsync(FixMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyAMessageOfAnAppSentDuringAnAnswerWaitsUnseenAfterTheQueuedQuestion()
        {
            var sent = new List<string>();
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string question, HyphaContext _, CancellationToken _) => sent.Add(question))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Text("The first answer"), token));
            this.client.Setup(client => client.AskAsync("Second", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string question, HyphaContext _, CancellationToken _) => sent.Add(question))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The second answer"), Finished()));
            this.client.Setup(client => client.SendAppMessageAsync(FixMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string message, HyphaContext _, CancellationToken _) => sent.Add(message))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The batch waits for you."), Finished()));

            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.SendAppMessage(FixMessage);
            this.viewModel.Draft = "Second";
            await this.viewModel.SendAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sent, Is.EqualTo(FirstQuestionOnly));
                Assert.That(this.viewModel.Items, Is.EqualTo(new[] { new HyphaChatItem(HyphaChatItemKind.Question, "First"), Answer("The first answer") }));
                Assert.That(this.viewModel.QueuedQuestion, Is.EqualTo("Second"));
            }

            this.viewModel.SendNow();
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sent, Is.EqualTo(new[] { "First", "Second", FixMessage }));
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "First"),
                    Answer("The first answer"),
                    new HyphaChatItem(HyphaChatItemKind.Question, "Second"),
                    Answer("The second answer"),
                    Answer("The batch waits for you.")
                }));
                Assert.That(this.viewModel.IsAnswering, Is.False);
            }
        }

        [Test]
        public async Task VerifyTheSameMessageOfAnAppSentAgainBeforeItsAnswerIsSentOnce()
        {
            var sent = new List<string>();
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string question, HyphaContext _, CancellationToken _) => sent.Add(question))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Text("The first answer"), token));
            this.client.Setup(client => client.AskAsync("Second", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string question, HyphaContext _, CancellationToken _) => sent.Add(question))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The second answer"), Finished()));
            this.client.Setup(client => client.SendAppMessageAsync(FixMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string message, HyphaContext _, CancellationToken _) =>
                {
                    sent.Add(message);

                    // A redrawn app sends its request again while Hypha answers it.
                    this.viewModel.SendAppMessage(FixMessage);
                })
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The batch waits for you."), Finished()));
            this.client.Setup(client => client.SendAppMessageAsync(RadioMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string message, HyphaContext _, CancellationToken _) => sent.Add(message))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The radio is fixed."), Finished()));

            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.SendAppMessage(FixMessage);
            this.viewModel.SendAppMessage(FixMessage);
            this.viewModel.SendAppMessage(RadioMessage);
            this.viewModel.SendAppMessage(RadioMessage);
            this.viewModel.Draft = "Second";
            await this.viewModel.SendAsync();
            this.viewModel.SendNow();
            await first;

            Assert.That(sent, Is.EqualTo(EachRequestOnce));
        }

        [Test]
        public async Task VerifyStopDropsTheMessagesOfTheAppsThatWait()
        {
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => StreamUntilStopped(Text("The first answer"), token));

            this.viewModel.Draft = "First";
            var first = this.viewModel.SendAsync();
            this.viewModel.SendAppMessage(FixMessage);
            this.viewModel.Stop();
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(this.viewModel.Items[^1], Is.EqualTo(Answer("The first answer")));
                this.client.Verify(client => client.SendAppMessageAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyAnAnswerThatFailsShowsAnErrorIsLoggedAndTheQueueGoesOn()
        {
            var failure = new InvalidOperationException("The answer failed.");
            var appContexts = new List<string>();
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext _, CancellationToken _) => this.viewModel.SendAppMessage(FixMessage))
                .Returns(AnswerThenFail(failure));
            this.client.Setup(client => client.SendAppMessageAsync(FixMessage, It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => appContexts.Add(context.AppContext))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("The batch waits for you."), Finished()));

            this.viewModel.SetAppContext(ReviewApp, "The user rejected the batch.");
            await this.AskAsync("First");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Question, "First"),
                    Answer("The mass "),
                    new HyphaChatItem(HyphaChatItemKind.Error, HyphaPanelViewModel.AnswerFailureMessage),
                    Answer("The batch waits for you.")
                }));
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(appContexts, Is.EqualTo(new[] { $"{ReviewApp.ResourceUri}: The user rejected the batch." }), "What the failed answer may not have told Hypha is sent again.");
                this.logger.Verify(log => log.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), failure, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyAMessageOfAnAppWhoseContextCannotBeReadShowsAnErrorIsLoggedAndTheNextQuestionStillGoes()
        {
            var failure = new InvalidOperationException("The project could not be read.");
            var appContexts = new List<string>();
            this.workspaceProject.SetupSequence(project => project.ProjectId).Throws(failure).Returns((string)null);
            this.client.Setup(client => client.AskAsync("First", It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Callback((string _, HyphaContext context, CancellationToken _) => appContexts.Add(context.AppContext))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, Text("Answer"), Finished()));

            this.viewModel.SetAppContext(ReviewApp, "The user rejected the batch.");
            this.viewModel.SendAppMessage(FixMessage);
            await this.AskAsync("First");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Items, Is.EqualTo(new[]
                {
                    new HyphaChatItem(HyphaChatItemKind.Error, HyphaPanelViewModel.AnswerFailureMessage),
                    new HyphaChatItem(HyphaChatItemKind.Question, "First"),
                    Answer("Answer")
                }));
                Assert.That(this.viewModel.IsAnswering, Is.False);
                Assert.That(appContexts, Is.EqualTo(new[] { $"{ReviewApp.ResourceUri}: The user rejected the batch." }), "What the failed message could not tell Hypha goes with the next question.");
                this.logger.Verify(log => log.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), failure, It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
                this.client.Verify(client => client.SendAppMessageAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        private static HyphaUpdate Text(string text) => new(HyphaUpdateKind.Text, text);

        private static HyphaChatItem Answer(string markdown) => new(HyphaChatItemKind.Answer, markdown, Html: HyphaMarkdown.ToSafeHtml(markdown));

        private static HyphaUpdate Reasoning(string text) => new(HyphaUpdateKind.Reasoning, text);

        private static HyphaUpdate Finished() => new(HyphaUpdateKind.Finished);

        private static async IAsyncEnumerable<HyphaUpdate> Stream([EnumeratorCancellation] CancellationToken token, params HyphaUpdate[] updates)
        {
            foreach (var update in updates)
            {
                token.ThrowIfCancellationRequested();
                await Task.Yield();
                yield return update;
            }
        }

        private static async IAsyncEnumerable<HyphaUpdate> AnswerThenFail(Exception failure)
        {
            await Task.Yield();
            yield return Text("The mass ");
            throw failure;
        }

        private static async IAsyncEnumerable<HyphaUpdate> StreamUntilStopped(HyphaUpdate first, [EnumeratorCancellation] CancellationToken token)
        {
            yield return first;

            var stopped = false;

            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                stopped = true;
            }

            if (!stopped)
            {
                yield return Finished();
            }
        }

        private async IAsyncEnumerable<HyphaUpdate> ReasonThenAnswer(TimeSpan reasoningTime, [EnumeratorCancellation] CancellationToken token)
        {
            await Task.Yield();
            yield return Reasoning("The user wants ");
            token.ThrowIfCancellationRequested();
            yield return Reasoning("the dry mass.");
            this.timeProvider.Advance(reasoningTime);
            yield return Text("125.8 kg.");
            yield return Finished();
        }

        private Task AskAsync(string question)
        {
            this.viewModel.Draft = question;

            return this.viewModel.SendAsync();
        }

        private void SetUpAnswer(params HyphaUpdate[] updates)
        {
            this.client.Setup(client => client.AskAsync(It.IsAny<string>(), It.IsAny<HyphaContext>(), It.IsAny<CancellationToken>()))
                .Returns((string _, HyphaContext _, CancellationToken token) => Stream(token, updates));
        }
    }
}
