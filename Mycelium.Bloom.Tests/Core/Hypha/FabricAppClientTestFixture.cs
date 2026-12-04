// ------------------------------------------------------------------------------------------------
// <copyright file="FabricAppClientTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Hypha
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.TestHost;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;

    using ModelContextProtocol;
    using ModelContextProtocol.Extensions.Apps;
    using ModelContextProtocol.Protocol;
    using ModelContextProtocol.Server;

    using Mycelium.Bloom.Core.Hypha;

    [TestFixture]
    public sealed class FabricAppClientTestFixture
    {
        private const string AppUri = "ui://fabric/review-batch.html";

        private const string AppPage = "<!doctype html><title>Batch review</title>";

        private WebApplication fabric;

        private FabricNetwork network;

        private HttpClient httpClient;

        private FabricAppClient client;

        private int modelToolCalls;

        [SetUp]
        public async Task SetUp()
        {
            this.modelToolCalls = 0;

            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseTestServer();

            builder.Services.AddMcpServer()
                .WithHttpTransport()
                .WithTools(
                [
                    CreateTool("decide_batch", Decide, McpUiToolVisibility.App),
                    CreateTool("check_requirements", () => "26 requirements"),
                    CreateTool("plan_batch", () => ++this.modelToolCalls, McpUiToolVisibility.Model),
                    CreateTool("sum_attribute", string () => throw new McpException("No attribute has this name."))
                ])
                .WithResources(
                [
                    McpServerResource.Create(() => AppPage, new McpServerResourceCreateOptions { UriTemplate = AppUri, Name = "review", MimeType = McpApps.HtmlMimeType }),
                    McpServerResource.Create(() => "notes", new McpServerResourceCreateOptions { UriTemplate = "text://fabric/notes", Name = "notes", MimeType = "text/plain" })
                ]);

            this.fabric = builder.Build();
            this.fabric.MapMcp($"/{FabricAppClient.McpPath}");
            await this.fabric.StartAsync();

            this.network = new FabricNetwork(this.fabric.GetTestServer().CreateHandler());
            this.httpClient = new HttpClient(this.network) { BaseAddress = new Uri("http://fabric.test/") };
            this.client = new FabricAppClient(this.httpClient, NullLoggerFactory.Instance);
        }

        [TearDown]
        public async Task TearDown()
        {
            this.httpClient.Dispose();
            this.network.Dispose();
            await this.fabric.DisposeAsync();
        }

        [Test]
        public void VerifyTheClientNeedsTheAddressOfFabric()
        {
            using var withoutAddress = new HttpClient();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new FabricAppClient(null, NullLoggerFactory.Instance), Throws.ArgumentNullException);
                Assert.That(() => new FabricAppClient(this.httpClient, null), Throws.ArgumentNullException);
                Assert.That(() => new FabricAppClient(withoutAddress, NullLoggerFactory.Instance), Throws.ArgumentException);
            }
        }

        [Test]
        public async Task VerifyThePageOfAnAppIsRead()
        {
            var page = await this.client.ReadAppAsync(AppUri, CancellationToken.None);

            Assert.That(page.Value, Is.EqualTo(AppPage));
        }

        [TestCase("text://fabric/notes")]
        [TestCase("ui://fabric/unknown.html")]
        public async Task VerifyAResourceThatIsNotAnAppGivesAnError(string resourceUri)
        {
            var page = await this.client.ReadAppAsync(resourceUri, CancellationToken.None);

            Assert.That(page.IsError, Is.True);
        }

        [Test]
        public async Task VerifyAnAppCallsItsToolAndGetsTheWholeResult()
        {
            var arguments = new Dictionary<string, JsonElement> { ["batchId"] = JsonSerializer.SerializeToElement("batch-1") };

            var result = await this.client.CallToolAsync("decide_batch", arguments, CancellationToken.None);

            var structured = result.Value.GetProperty("structuredContent");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("batchId").GetString(), Is.EqualTo("batch-1"));
                Assert.That(structured.GetProperty("showsApps").GetBoolean(), Is.True, "Fabric sends the data of the views only to a client that shows the apps.");
                Assert.That(result.Value.GetProperty("content")[0].GetProperty("text").GetString(), Is.EqualTo("Applied."));
            }
        }

        [Test]
        public async Task VerifyAToolThatNamesNoAudienceIsOpenToTheApps()
        {
            var result = await this.client.CallToolAsync("check_requirements", null, CancellationToken.None);

            Assert.That(result.IsError, Is.False);
        }

        [TestCase("plan_batch")]
        [TestCase("unknown_tool")]
        public async Task VerifyAToolThatIsNotForTheAppsIsRefusedWithoutACall(string toolName)
        {
            var result = await this.client.CallToolAsync(toolName, null, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.FirstError.Type, Is.EqualTo(ErrorType.Forbidden));
                Assert.That(result.FirstError.Description, Does.Contain(toolName));
                Assert.That(this.modelToolCalls, Is.Zero);
            }
        }

        [Test]
        public async Task VerifyTheFailureOfAToolGoesToTheApp()
        {
            var result = await this.client.CallToolAsync("sum_attribute", null, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value.GetProperty("isError").GetBoolean(), Is.True);
                Assert.That(result.Value.GetProperty("content")[0].GetProperty("text").GetString(), Does.Contain("No attribute has this name."));
            }
        }

        [Test]
        public async Task VerifyAnAppWorksAgainOnceFabricIsBack()
        {
            this.network.IsDown = true;
            var whileDown = await this.client.CallToolAsync("check_requirements", null, CancellationToken.None);

            this.network.IsDown = false;
            var onceBack = await this.client.CallToolAsync("check_requirements", null, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileDown.FirstError.Description, Does.Contain("http://fabric.test/"));
                Assert.That(onceBack.IsError, Is.False);
            }
        }

        [TestCase("text/html", "<p>Sign in</p>")]
        [TestCase("application/json", "<p>Sign in</p>")]
        [TestCase("application/json", "{}")]
        public async Task VerifyAnAnswerThatIsNotMcpGivesAnError(string mediaType, string body)
        {
            this.network.Answer = () => new HttpResponseMessage { Content = new StringContent(body, Encoding.UTF8, mediaType) };

            var page = await this.client.ReadAppAsync(AppUri, CancellationToken.None);

            Assert.That(page.IsError, Is.True);
        }

        private static CallToolResult Decide(string batchId, McpServer server)
        {
            return new CallToolResult
            {
                Content = [new TextContentBlock { Text = "Applied." }],
                StructuredContent = JsonSerializer.SerializeToElement(new { batchId, showsApps = McpApps.GetUiCapability(server.ClientCapabilities) is not null })
            };
        }

        private static McpServerTool CreateTool(string name, Delegate method, string visibility = null)
        {
            var options = new McpServerToolCreateOptions { Name = name };

            if (visibility is not null)
            {
                options.Meta = new JsonObject { ["ui"] = new JsonObject { ["resourceUri"] = AppUri, ["visibility"] = new JsonArray(visibility) } };
            }

            return McpServerTool.Create(method, options);
        }

        /// <summary>
        /// The network between Bloom and Fabric, which the test can cut.
        /// </summary>
        private sealed class FabricNetwork(HttpMessageHandler fabric) : DelegatingHandler(fabric)
        {
            public bool IsDown { get; set; }

            public Func<HttpResponseMessage> Answer { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (this.Answer is not null)
                {
                    return Task.FromResult(this.Answer());
                }

                return this.IsDown ? throw new HttpRequestException("Connection refused") : base.SendAsync(request, cancellationToken);
            }
        }
    }
}
