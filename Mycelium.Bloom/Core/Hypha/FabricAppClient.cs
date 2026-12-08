// ------------------------------------------------------------------------------------------------
// <copyright file="FabricAppClient.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Hypha
{
    using System.Text.Json;

    using ErrorOr;

    using ModelContextProtocol;
    using ModelContextProtocol.Client;
    using ModelContextProtocol.Extensions.Apps;
    using ModelContextProtocol.Protocol;

    /// <summary>
    /// Serves the MCP Apps from the MCP server of Fabric, over HTTP. Each request opens its own MCP session, so it never meets a
    /// session that Fabric has closed; Fabric keeps the state of the model and of the batches outside the sessions.
    /// </summary>
    public sealed class FabricAppClient : IFabricAppClient
    {
        /// <summary>
        /// The path of the MCP server, relative to the Fabric address.
        /// </summary>
        public const string McpPath = "mcp";

        /// <summary>
        /// What Bloom tells Fabric about itself: it shows the MCP Apps, so the results carry the data of the views.
        /// </summary>
        private static readonly McpClientOptions ClientOptions = new()
        {
            ClientInfo = new Implementation { Name = "Mycelium Bloom", Version = typeof(FabricAppClient).Assembly.GetName().Version?.ToString() ?? "0.0.0" },
            Capabilities = new ClientCapabilities
            {
                Extensions = new Dictionary<string, object>
                {
                    [McpApps.ExtensionId] = JsonSerializer.SerializeToElement(new McpUiClientCapabilities { MimeTypes = [McpApps.HtmlMimeType] }, McpApps.SerializerOptions)
                }
            }
        };

        /// <summary>
        /// The HTTP client whose base address is the Fabric host.
        /// </summary>
        private readonly HttpClient httpClient;

        /// <summary>
        /// The factory of the loggers of the MCP sessions.
        /// </summary>
        private readonly ILoggerFactory loggerFactory;

        /// <summary>
        /// The logger of failed exchanges with Fabric.
        /// </summary>
        private readonly ILogger<FabricAppClient> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="FabricAppClient" /> class.
        /// </summary>
        /// <param name="httpClient">The HTTP client whose base address is the Fabric host.</param>
        /// <param name="loggerFactory">The factory of the loggers.</param>
        public FabricAppClient(HttpClient httpClient, ILoggerFactory loggerFactory)
        {
            ArgumentNullException.ThrowIfNull(httpClient);
            ArgumentNullException.ThrowIfNull(loggerFactory);

            if (httpClient.BaseAddress is null)
            {
                throw new ArgumentException("The HTTP client must have the Fabric address as base address.", nameof(httpClient));
            }

            this.httpClient = httpClient;
            this.loggerFactory = loggerFactory;
            this.logger = loggerFactory.CreateLogger<FabricAppClient>();
        }

        /// <summary>
        /// Reads the page of an app.
        /// </summary>
        /// <param name="resourceUri">The URI of the app, such as <c>ui://fabric/review-batch.html</c>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The HTML of the app, or an error when Fabric has no such app or cannot be read.</returns>
        public Task<ErrorOr<string>> ReadAppAsync(string resourceUri, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceUri);

            return this.AskFabricAsync<string>(
                async client =>
                {
                    var resource = await client.ReadResourceAsync(resourceUri, cancellationToken: cancellationToken);
                    var page = resource.Contents.OfType<TextResourceContents>().FirstOrDefault(content => content.MimeType == McpApps.HtmlMimeType);

                    return page is null ? Error.NotFound("FabricApp.Page", $"Fabric has no app at {resourceUri}.") : page.Text;
                },
                cancellationToken);
        }

        /// <summary>
        /// Calls a tool for an app, without the language model. Only the tools that Fabric opens to the apps are called.
        /// </summary>
        /// <param name="toolName">The name of the tool.</param>
        /// <param name="arguments">The arguments of the call; <c>null</c> for none.</param>
        /// <param name="cancellationToken">Cancels the call.</param>
        /// <returns>
        /// The whole MCP result of the tool, a failure of the tool included, or an error when the app may not call the tool or
        /// Fabric cannot answer.
        /// </returns>
        public Task<ErrorOr<JsonElement>> CallToolAsync(string toolName, IDictionary<string, JsonElement> arguments, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

            return this.AskFabricAsync<JsonElement>(
                async client =>
                {
                    var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);

                    if (!tools.Any(tool => tool.Name == toolName && IsForApps(tool)))
                    {
                        this.logger.LogWarning("Bloom refused the call of {ToolName} by an app", toolName);

                        return Error.Forbidden("FabricApp.Tool", $"An app may not call the tool '{toolName}'.");
                    }

                    var result = await client.CallToolAsync(new CallToolRequestParams { Name = toolName, Arguments = arguments }, cancellationToken);

                    return JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);
                },
                cancellationToken);
        }

        /// <summary>
        /// Tells whether the apps may call a tool: a tool that names no audience is open to the apps and to the language model.
        /// </summary>
        /// <param name="tool">The tool.</param>
        /// <returns><c>true</c> when the apps may call the tool.</returns>
        private static bool IsForApps(McpClientTool tool)
        {
            var visibility = tool.ProtocolTool.Meta?["ui"]?.Deserialize<McpUiToolMeta>(McpApps.SerializerOptions)?.Visibility;

            return visibility is null || visibility.Count == 0 || visibility.Contains(McpUiToolVisibility.App);
        }

        /// <summary>
        /// Opens an MCP session with Fabric for one request, and turns a failure into an error for the user.
        /// </summary>
        /// <typeparam name="TResult">The type of what Fabric gives.</typeparam>
        /// <param name="request">The request, made in the session.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The result of the request, or an error.</returns>
        private async Task<ErrorOr<TResult>> AskFabricAsync<TResult>(Func<McpClient, Task<ErrorOr<TResult>>> request, CancellationToken cancellationToken)
        {
            var endpoint = new Uri(this.httpClient.BaseAddress, McpPath);
            var options = new HttpClientTransportOptions { Endpoint = endpoint, Name = "Fabric MCP", TransportMode = HttpTransportMode.StreamableHttp };

            try
            {
                await using var transport = new HttpClientTransport(options, this.httpClient, this.loggerFactory);
                await using var client = await McpClient.CreateAsync(transport, ClientOptions, this.loggerFactory, cancellationToken);

                return await request(client);
            }
            catch (McpException exception)
            {
                this.logger.LogWarning(exception, "Fabric refused a request of an app");

                return Error.Failure("FabricApp.Refused", exception.Message);
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or TimeoutException)
            {
                this.logger.LogWarning(exception, "Bloom could not reach the MCP server of Fabric at {Endpoint}", endpoint);

                return Error.Unexpected("FabricApp.Unreachable", $"Bloom cannot reach Fabric at {this.httpClient.BaseAddress}. Check that the Fabric host runs.");
            }
        }
    }
}
