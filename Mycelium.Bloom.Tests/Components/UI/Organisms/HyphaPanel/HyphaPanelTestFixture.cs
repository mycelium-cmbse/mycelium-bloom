// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaPanelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.HyphaPanel
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.JSInterop;

    using Moq;

    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Hypha;

    using McpAppFrameComponent = Mycelium.Bloom.Components.UI.Molecules.McpAppFrame.McpAppFrame;
    using HyphaPanelComponent = Mycelium.Bloom.Components.UI.Organisms.HyphaPanel.HyphaPanel;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class HyphaPanelTestFixture : BunitContext
    {
        private static readonly string[] ReasoningLabels = ["Thought for 6 seconds", "Thinking…", "Thought"];

        private static readonly string[] ToolCallsDone = ["true", "false"];

        private const string FollowModule = "./Components/UI/Organisms/HyphaPanel/HyphaPanel.razor.js";

        private readonly Mock<IHyphaPanelViewModel> viewModel = new(MockBehavior.Strict);

        private readonly BunitJSModuleInterop module;

        private readonly BunitJSModuleInterop answerFollow;

        private IReadOnlyList<HyphaChatItem> items = [];

        private bool isAnswering;

        private bool isThinking;

        private string queuedQuestion;

        private bool isLoadingHistory;

        public HyphaPanelTestFixture()
        {
            BlueprintTestSetup.Configure(this);

            this.viewModel.SetupGet(model => model.Items).Returns(() => this.items);
            this.viewModel.SetupGet(model => model.IsAnswering).Returns(() => this.isAnswering);
            this.viewModel.SetupGet(model => model.IsThinking).Returns(() => this.isThinking);
            this.viewModel.SetupGet(model => model.QueuedQuestion).Returns(() => this.queuedQuestion);
            this.viewModel.SetupGet(model => model.IsLoadingHistory).Returns(() => this.isLoadingHistory);
            this.viewModel.SetupProperty(model => model.Draft, string.Empty);
            this.viewModel.Setup(model => model.OpenAsync()).Returns(Task.CompletedTask);
            this.viewModel.Setup(model => model.SendAsync()).Returns(Task.CompletedTask);
            this.viewModel.Setup(model => model.SendNow());
            this.viewModel.Setup(model => model.Stop());

            this.Services.AddSingleton(this.viewModel.Object);

            this.module = this.JSInterop.SetupModule(FollowModule);
            this.answerFollow = this.module.SetupModule("followAnswers", _ => true);
            this.answerFollow.SetupVoid("dispose").SetVoidResult();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.DisposeAsync();
        }

        [Test]
        public async Task VerifyOpeningThePanelReadsTheConversationBackThenInvitesAQuestion()
        {
            this.isLoadingHistory = true;
            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-transcript']").TextContent, Does.Not.Contain("Ask Hypha about the model"));
                this.viewModel.Verify(model => model.OpenAsync(), Times.Once);
            }

            this.isLoadingHistory = false;
            await this.NotifyAsync(panel, nameof(IHyphaPanelViewModel.IsLoadingHistory));

            panel.WaitForAssertion(() => Assert.That(panel.Find("[data-testid='hypha-transcript']").TextContent, Does.Contain("Ask Hypha about the model")));
        }

        [Test]
        public void VerifyEachRowShowsWhatHyphaDid()
        {
            this.items =
            [
                new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass"),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "The user wants the dry mass.", IsDone: true, Duration: TimeSpan.FromSeconds(6.4)),
                new HyphaChatItem(HyphaChatItemKind.ToolCall, "Sum attribute", "call-1", IsDone: true),
                new HyphaChatItem(HyphaChatItemKind.Answer, "The dry mass is **125.8 kg**.", Html: "<p>The dry mass is <strong>125.8 kg</strong>.</p>"),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "Now the power."),
                new HyphaChatItem(HyphaChatItemKind.ToolCall, "Sum attribute", "call-2"),
                new HyphaChatItem(HyphaChatItemKind.Reasoning, "Read back from Fabric.", IsDone: true),
                new HyphaChatItem(HyphaChatItemKind.Error, "Hypha cannot reach Fabric.")
            ];

            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-question']").TextContent, Is.EqualTo("Give me the dry mass"));
                Assert.That(panel.FindAll("[data-testid='hypha-reasoning-label']").Select(label => label.TextContent), Is.EqualTo(ReasoningLabels));
                Assert.That(panel.FindAll("[data-testid='hypha-reasoning']").Any(reasoning => reasoning.HasAttribute("open")), Is.False, "The reasoning starts folded.");
                Assert.That(panel.FindAll("[data-testid='hypha-tool-call']").Select(line => line.GetAttribute("data-done")), Is.EqualTo(ToolCallsDone));
                Assert.That(panel.Find("[data-testid='hypha-answer'] strong").TextContent, Is.EqualTo("125.8 kg"));
                Assert.That(panel.Find("[data-testid='hypha-error']").GetAttribute("role"), Is.EqualTo("alert"));
                Assert.That(panel.Find("[data-testid='hypha-error']").TextContent, Does.Contain("cannot reach Fabric"));
            }
        }

        [Test]
        public void VerifyAnAnswerShowsTheHtmlOfItsRowWithoutConvertingItsText()
        {
            this.items = [new HyphaChatItem(HyphaChatItemKind.Answer, "**Markdown of the row**", Html: "<p>HTML of the row</p>")];

            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-answer']").TextContent.Trim(), Is.EqualTo("HTML of the row"));
                Assert.That(panel.FindAll("[data-testid='hypha-answer'] strong"), Is.Empty);
            }
        }

        [Test]
        public void VerifyAnAppIsShownInTheConversation()
        {
            var app = new HyphaApp("app-1", "ui://fabric/review-batch.html", default, default);
            this.items = [new HyphaChatItem(HyphaChatItemKind.App, string.Empty, App: app)];
            var appViewModel = new Mock<IMcpAppViewModel>();
            appViewModel.Setup(model => model.ReadAppAsync(It.IsAny<CancellationToken>())).ReturnsAsync((string)null);
            this.Services.AddSingleton<Func<HyphaApp, IMcpAppViewModel>>(_ => appViewModel.Object);

            var frame = this.Render<HyphaPanelComponent>().FindComponent<McpAppFrameComponent>();

            Assert.That(frame.Instance.App, Is.SameAs(app));
        }

        [Test]
        public void VerifyTheConversationOpensEachTimeThePanelIsShown()
        {
            var panel = this.Render<HyphaPanelComponent>(parameters => parameters.Add(component => component.IsHidden, true));
            this.viewModel.Verify(model => model.OpenAsync(), Times.Never);

            panel.Render(parameters => parameters.Add(component => component.IsHidden, false));
            panel.Render(parameters => parameters.Add(component => component.Class, "other"));
            this.viewModel.Verify(model => model.OpenAsync(), Times.Once);

            panel.Render(parameters => parameters.Add(component => component.IsHidden, true));
            panel.Render(parameters => parameters.Add(component => component.IsHidden, false));
            this.viewModel.Verify(model => model.OpenAsync(), Times.Exactly(2));
        }

        [Test]
        public async Task VerifyTheTranscriptFollowsTheAnswersUntilThePanelLeaves()
        {
            var panel = this.Render<HyphaPanelComponent>();
            panel.Render(parameters => parameters.Add(component => component.IsHidden, true));
            var follows = this.module.Invocations["followAnswers"];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(follows, Has.Count.EqualTo(1), "The follow starts once, at the first render.");
                Assert.That(follows[0].Arguments[0], Is.TypeOf<ElementReference>(), "The transcript, the only element that the panel refers to.");
                Assert.That(this.answerFollow.Invocations["dispose"], Is.Empty);
            }

            await panel.Instance.DisposeAsync();

            Assert.That(this.answerFollow.Invocations["dispose"], Has.Count.EqualTo(1));
        }

        [Test]
        public void VerifyAFollowThatTheBrowserRefusesLeavesTheConversationAsItIs()
        {
            var logger = new Mock<ILogger<HyphaPanelComponent>>();
            var browser = new Mock<IJSRuntime>();
            browser.Setup(runtime => runtime.InvokeAsync<IJSObjectReference>("import", It.IsAny<object[]>())).ThrowsAsync(new JSException("The module cannot load."));
            this.Services.AddSingleton(logger.Object);
            this.Services.AddSingleton(browser.Object);
            this.items = [new HyphaChatItem(HyphaChatItemKind.Question, "Give me the dry mass")];

            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-question']").TextContent, Is.EqualTo("Give me the dry mass"));
                logger.Verify(log => log.Log(LogLevel.Warning, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), It.IsAny<JSException>(), It.IsAny<Func<It.IsAnyType, Exception, string>>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyTheDotsShowWhileHyphaThinks()
        {
            this.isAnswering = true;
            this.isThinking = true;
            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-thinking']").GetAttribute("role"), Is.EqualTo("status"));
                Assert.That(panel.Find("[data-testid='hypha-transcript']").GetAttribute("aria-busy"), Is.EqualTo("true"));
            }

            this.isThinking = false;
            await this.NotifyAsync(panel, nameof(IHyphaPanelViewModel.IsThinking));

            panel.WaitForAssertion(() => Assert.That(panel.FindAll("[data-testid='hypha-thinking']"), Is.Empty));
        }

        [Test]
        public void VerifyOnlyEnterSendsTheQuestionFromTheField()
        {
            var panel = this.Render<HyphaPanelComponent>();

            panel.Find("[data-testid='hypha-input']").Input("Give me the dry mass");
            panel.Find("[data-testid='hypha-input']").KeyDown(new KeyboardEventArgs { Key = "a" });
            panel.Find("[data-testid='hypha-input']").KeyDown(new KeyboardEventArgs { Key = "Enter", IsComposing = true });

            this.viewModel.Verify(model => model.SendAsync(), Times.Never, "A key that composes a character sends nothing.");

            panel.Find("[data-testid='hypha-input']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Object.Draft, Is.EqualTo("Give me the dry mass"));
                this.viewModel.Verify(model => model.SendAsync(), Times.Once);
            }
        }

        [Test]
        public void VerifyTheSendButtonSendsOnlyATypedQuestion()
        {
            var panel = this.Render<HyphaPanelComponent>();

            Assert.That(panel.Find("[data-testid='hypha-send']").HasAttribute("disabled"), Is.True);

            panel.Find("[data-testid='hypha-input']").Input("Give me the dry mass");
            panel.Find("[data-testid='hypha-send']").Click();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.Find("[data-testid='hypha-send']").HasAttribute("disabled"), Is.False);
                this.viewModel.Verify(model => model.SendAsync(), Times.Once);
            }
        }

        [Test]
        public void VerifyStopAndSendNowWhileHyphaAnswers()
        {
            this.isAnswering = true;
            this.queuedQuestion = "Then the power";
            var panel = this.Render<HyphaPanelComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.FindAll("[data-testid='hypha-send']"), Is.Empty);
                Assert.That(panel.Find("[data-testid='hypha-queued']").TextContent, Does.Contain("Then the power"));
            }

            panel.Find("[data-testid='hypha-stop']").Click();
            panel.Find("[data-testid='hypha-send-now']").Click();

            using (Assert.EnterMultipleScope())
            {
                this.viewModel.Verify(model => model.Stop(), Times.Once);
                this.viewModel.Verify(model => model.SendNow(), Times.Once);
                this.viewModel.Verify(model => model.SendAsync(), Times.Never);
            }
        }

        [Test]
        public void VerifyTheCloseButtonAsksTheWorkspaceToFoldThePanel()
        {
            var closed = 0;
            var panel = this.Render<HyphaPanelComponent>(parameters => parameters.Add(component => component.CloseRequested, () => closed++));

            panel.Find("[data-testid='hypha-close']").Click();

            Assert.That(closed, Is.EqualTo(1));
        }

        private Task NotifyAsync(IRenderedComponent<HyphaPanelComponent> panel, string propertyName)
        {
            return panel.InvokeAsync(() => this.viewModel.Raise(model => model.PropertyChanged += null, new PropertyChangedEventArgs(propertyName)));
        }
    }
}
