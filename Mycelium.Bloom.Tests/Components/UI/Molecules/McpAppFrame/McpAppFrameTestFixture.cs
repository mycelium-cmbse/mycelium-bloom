// ------------------------------------------------------------------------------------------------
// <copyright file="McpAppFrameTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.McpAppFrame
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.JSInterop;

    using Moq;

    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Hypha;

    using McpAppFrameComponent = Mycelium.Bloom.Components.UI.Molecules.McpAppFrame.McpAppFrame;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class McpAppFrameTestFixture : BunitContext
    {
        private static readonly HyphaApp App = new("app-1", "ui://fabric/review-batch.html", JsonSerializer.SerializeToElement(new { batch = 1 }), JsonSerializer.SerializeToElement(new { content = "3 changes" }));

        private readonly Mock<IMcpAppViewModel> viewModel = new(MockBehavior.Strict);

        private readonly List<HyphaApp> createdFor = [];

        private readonly BunitJSModuleInterop module;

        private readonly BunitJSModuleInterop shownApp;

        private string problem;

        private string foldedTitle;

        public McpAppFrameTestFixture()
        {
            BlueprintTestSetup.Configure(this);

            this.viewModel.SetupGet(model => model.App).Returns(App);
            this.viewModel.SetupGet(model => model.Problem).Returns(() => this.problem);
            this.viewModel.SetupGet(model => model.FoldedTitle).Returns(() => this.foldedTitle);
            this.viewModel.Setup(model => model.Fold(It.IsAny<string>())).Callback<string>(title =>
            {
                this.foldedTitle = title;
                this.viewModel.Raise(model => model.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IMcpAppViewModel.FoldedTitle)));
            });
            this.viewModel.Setup(model => model.ReadAppAsync(It.IsAny<CancellationToken>())).ReturnsAsync("<!doctype html>");
            this.Services.AddSingleton<Func<HyphaApp, IMcpAppViewModel>>(app =>
            {
                this.createdFor.Add(app);
                return this.viewModel.Object;
            });

            this.module = this.JSInterop.SetupModule("./Components/UI/Molecules/McpAppFrame/McpAppFrame.razor.js");
            this.shownApp = this.module.SetupModule("showApp", _ => true);
            this.shownApp.SetupVoid("dispose").SetVoidResult();
            this.shownApp.SetupVoid("open").SetVoidResult();
            this.shownApp.SetupVoid("close").SetVoidResult();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.DisposeAsync();
        }

        [Test]
        public async Task VerifyTheAppIsShownWithWhatItsToolGaveUntilTheComponentGoes()
        {
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            var arguments = this.module.Invocations["showApp"].Single().Arguments;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.createdFor, Is.EqualTo(new[] { App }), "Each app has its own ViewModel.");
                Assert.That(frame.Find("iframe").GetAttribute("sandbox"), Is.EqualTo("allow-scripts"), "The app must not reach Bloom.");
                Assert.That(arguments.Skip(2).Take(3), Is.EqualTo(new object[] { "<!doctype html>", App.ToolInput, App.ToolResult }));
                Assert.That(this.shownApp.Invocations["dispose"], Is.Empty);
            }

            await frame.Instance.DisposeAsync();

            Assert.That(this.shownApp.Invocations["dispose"], Has.Count.EqualTo(1));
        }

        [Test]
        public async Task VerifyTheProblemOfTheAppReplacesIt()
        {
            this.viewModel.Setup(model => model.ReadAppAsync(It.IsAny<CancellationToken>())).ReturnsAsync((string)null);

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            this.problem = "Bloom cannot reach Fabric.";
            await frame.InvokeAsync(() => this.viewModel.Raise(model => model.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IMcpAppViewModel.Problem))));

            frame.WaitForAssertion(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(frame.Find("[role='alert']").TextContent, Does.Contain("Bloom cannot reach Fabric."));
                    Assert.That(frame.FindAll("iframe"), Is.Empty);
                    Assert.That(this.module.Invocations["showApp"], Is.Empty, "An app that cannot be read is not shown.");
                }
            });
        }

        [Test]
        public void VerifyAnAppThatTheBrowserCannotShowIsReported()
        {
            var failure = new JSException("No such module");
            var browser = new Mock<IJSRuntime>();
            browser.Setup(runtime => runtime.InvokeAsync<IJSObjectReference>("import", It.IsAny<object[]>())).ThrowsAsync(failure);
            this.Services.AddSingleton(browser.Object);
            this.viewModel.Setup(model => model.ReportDisplayFailure(failure));

            this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            this.viewModel.Verify(model => model.ReportDisplayFailure(failure), Times.Once);
        }

        [Test]
        public async Task VerifyTheToolCallsOfTheAppGoToItsViewModel()
        {
            var answer = JsonSerializer.SerializeToElement(new { content = "Applied." });
            var longComment = new string('x', 100_000);
            this.viewModel.Setup(model => model.CallToolAsync("decide_batch", It.Is<IDictionary<string, JsonElement>>(arguments => arguments["comment"].GetString() == longComment), It.IsAny<CancellationToken>())).ReturnsAsync(answer);

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            var result = await frame.Instance.CallToolAsync("decide_batch", new TextStream(JsonSerializer.Serialize(new { comment = longComment })));

            Assert.That(result.GetProperty("content").GetString(), Is.EqualTo("Applied."));
        }

        [Test]
        public async Task VerifyTheTextForTheLanguageModelGoesToTheViewModelUnlessItIsTooLong()
        {
            this.viewModel.Setup(model => model.UpdateContext("The batch is applied."));
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            await frame.Instance.UpdateContextAsync(new TextStream("The batch is applied."));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => frame.Instance.UpdateContextAsync(new TextStream(new string('x', 17 * 1024))), Throws.InstanceOf<ArgumentOutOfRangeException>());
                this.viewModel.Verify(model => model.UpdateContext(It.IsAny<string>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyWhatTheAppAsksTheLanguageModelGoesToTheViewModelWhichSaysIfItIsSent()
        {
            this.viewModel.Setup(model => model.SendMessage("Fix the mass of the camera.")).Returns(true);
            this.viewModel.Setup(model => model.SendMessage(" \n ")).Returns(false);
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            var isSent = await frame.Instance.SendMessageAsync(new TextStream("Fix the mass of the camera."));
            var isBlankSent = await frame.Instance.SendMessageAsync(new TextStream(" \n "));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => frame.Instance.SendMessageAsync(new TextStream(new string('x', 17 * 1024))), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(isSent, Is.True);
                Assert.That(isBlankSent, Is.False);
                this.viewModel.Verify(model => model.SendMessage(It.IsAny<string>()), Times.Exactly(2));
            }
        }

        [Test]
        public async Task VerifyAnAppThatAsksForTheFullScreenIsFoldedIntoACardThatOpensIt()
        {
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            var cardsInTheConversation = frame.FindAll("[data-testid='mcp-app-open']").Count;

            await frame.Instance.FoldAsync("Trade-off");
            await frame.Find("[data-testid='mcp-app-open']").ClickAsync(new());
            await frame.Find("[data-testid='mcp-app-back']").ClickAsync(new());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cardsInTheConversation, Is.Zero, "An app shown in the conversation has no card.");
                Assert.That(frame.Find("[data-testid='mcp-app-open']").TextContent, Does.Contain("Trade-off").And.Contain("Click to open"));
                Assert.That(frame.Find("[data-testid='mcp-app-bar']").TextContent, Does.Contain("Trade-off").And.Contain("Back to conversation"));
                Assert.That(frame.FindAll("iframe"), Has.Count.EqualTo(1), "A folded app must stay in the page to keep its state.");
                Assert.That(this.shownApp.Invocations["open"], Has.Count.EqualTo(1));
                Assert.That(this.shownApp.Invocations["close"], Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyAnOpeningThatTheBrowserRefusesLeavesTheCardToTryAgain()
        {
            var failure = new JSException("The popover is not connected");
            this.shownApp.SetupVoid("open").SetException(failure);
            this.viewModel.Setup(model => model.ReportDisplayChangeFailure("open", It.IsAny<JSException>()));
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            await frame.Instance.FoldAsync("Trade-off");
            await frame.Find("[data-testid='mcp-app-open']").ClickAsync(new());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(frame.FindAll("[data-testid='mcp-app-open']"), Has.Count.EqualTo(1));
                this.viewModel.Verify(model => model.ReportDisplayChangeFailure("open", It.IsAny<JSException>()), Times.Once);
            }
        }

        /// <summary>
        /// The text that the browser streams to Bloom, refused over the size that Bloom allows, as Blazor does.
        /// </summary>
        private sealed class TextStream(string text) : IJSStreamReference
        {
            public long Length => Encoding.UTF8.GetByteCount(text);

            public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
            {
                ArgumentOutOfRangeException.ThrowIfGreaterThan(this.Length, maxAllowedSize, nameof(maxAllowedSize));

                return ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(text)));
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
