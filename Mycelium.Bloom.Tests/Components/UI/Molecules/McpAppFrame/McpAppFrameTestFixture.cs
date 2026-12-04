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
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using Bunit;

    using ErrorOr;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.JSInterop;

    using Moq;

    using Mycelium.Bloom.Core.Hypha;
    using Mycelium.Bloom.Tests.Common;

    using McpAppFrameComponent = Mycelium.Bloom.Components.UI.Molecules.McpAppFrame.McpAppFrame;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class McpAppFrameTestFixture : BunitContext
    {
        private static readonly HyphaApp App = new("app-1", "ui://fabric/review-batch.html", JsonSerializer.SerializeToElement(new { batch = 1 }), JsonSerializer.SerializeToElement(new { content = "3 changes" }));

        private readonly Mock<IFabricAppClient> client = new(MockBehavior.Strict);

        private readonly BunitJSModuleInterop module;

        private readonly BunitJSModuleInterop shownApp;

        public McpAppFrameTestFixture()
        {
            BlueprintTestSetup.Configure(this);

            this.client.Setup(fabric => fabric.ReadAppAsync(App.ResourceUri, It.IsAny<CancellationToken>())).ReturnsAsync("<!doctype html>");
            this.Services.AddSingleton(this.client.Object);

            this.module = this.JSInterop.SetupModule("./Components/UI/Molecules/McpAppFrame/McpAppFrame.razor.js");
            this.shownApp = this.module.SetupModule("showApp", _ => true);
            this.shownApp.SetupVoid("dispose").SetVoidResult();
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
                Assert.That(frame.Find("iframe").GetAttribute("sandbox"), Is.EqualTo("allow-scripts"), "The app must not reach Bloom.");
                Assert.That(arguments.Skip(1).Take(3), Is.EqualTo(new object[] { "<!doctype html>", App.ToolInput, App.ToolResult }));
                Assert.That(this.shownApp.Invocations["dispose"], Is.Empty);
            }

            await frame.Instance.DisposeAsync();

            Assert.That(this.shownApp.Invocations["dispose"], Has.Count.EqualTo(1));
        }

        [Test]
        public void VerifyAnAppThatCannotBeReadIsReplacedByTheReason()
        {
            this.client.Setup(fabric => fabric.ReadAppAsync(App.ResourceUri, It.IsAny<CancellationToken>())).ReturnsAsync(Error.Unexpected(description: "Bloom cannot reach Fabric."));

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(frame.Find("[role='alert']").TextContent, Does.Contain("Bloom cannot reach Fabric."));
                Assert.That(frame.FindAll("iframe"), Is.Empty);
            }
        }

        [Test]
        public void VerifyAnAppThatTheBrowserCannotShowIsReplacedByAMessage()
        {
            var browser = new Mock<IJSRuntime>();
            browser.Setup(runtime => runtime.InvokeAsync<IJSObjectReference>("import", It.IsAny<object[]>())).ThrowsAsync(new JSException("No such module"));
            this.Services.AddSingleton(browser.Object);

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));

            Assert.That(frame.Find("[role='alert']").TextContent, Does.Contain("Bloom cannot show this app."));
        }

        [Test]
        public async Task VerifyAnAppGetsTheResultOfTheToolItCalls()
        {
            var answer = JsonSerializer.SerializeToElement(new { content = "Applied." });
            var longComment = new string('x', 100_000);
            this.client.Setup(fabric => fabric.CallToolAsync("decide_batch", It.Is<IDictionary<string, JsonElement>>(arguments => arguments["comment"].GetString() == longComment), It.IsAny<CancellationToken>())).ReturnsAsync(answer);

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            var result = await frame.Instance.CallToolAsync("decide_batch", new TextStream(JsonSerializer.Serialize(new { comment = longComment })));

            Assert.That(result.GetProperty("content").GetString(), Is.EqualTo("Applied."));
        }

        [Test]
        public async Task VerifyAnAppGetsAFailedResultWhenFabricCannotAnswer()
        {
            this.client.Setup(fabric => fabric.CallToolAsync("plan_batch", It.IsAny<IDictionary<string, JsonElement>>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.Forbidden(description: "An app may not call the tool 'plan_batch'."));

            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App));
            var result = await frame.Instance.CallToolAsync("plan_batch", new TextStream("{}"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.GetProperty("isError").GetBoolean(), Is.True);
                Assert.That(result.GetProperty("content")[0].GetProperty("text").GetString(), Does.Contain("plan_batch"));
            }
        }

        [Test]
        public async Task VerifyTheTextForTheLanguageModelGoesToTheChat()
        {
            var contexts = new List<string>();
            var frame = this.Render<McpAppFrameComponent>(parameters => parameters.Add(component => component.App, App).Add(component => component.ContextChanged, contexts.Add));

            await frame.Instance.UpdateContextAsync(new TextStream("The batch is applied."));

            Assert.That(contexts, Is.EqualTo(new[] { "The batch is applied." }));
        }

        /// <summary>
        /// The text that the browser streams to Bloom.
        /// </summary>
        private sealed class TextStream(string text) : IJSStreamReference
        {
            public long Length => Encoding.UTF8.GetByteCount(text);

            public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
            {
                return ValueTask.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(text)));
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
