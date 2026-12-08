// ------------------------------------------------------------------------------------------------
// <copyright file="IFabricAppClient.cs" company="Starion Group S.A.">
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

    /// <summary>
    /// Serves the MCP Apps that Bloom shows: reads their page from the Fabric MCP server and relays their tool calls to it.
    /// </summary>
    public interface IFabricAppClient
    {
        /// <summary>
        /// Reads the page of an app.
        /// </summary>
        /// <param name="resourceUri">The URI of the app, such as <c>ui://fabric/review-batch.html</c>.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The HTML of the app, or an error when Fabric has no such app or cannot be read.</returns>
        Task<ErrorOr<string>> ReadAppAsync(string resourceUri, CancellationToken cancellationToken);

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
        Task<ErrorOr<JsonElement>> CallToolAsync(string toolName, IDictionary<string, JsonElement> arguments, CancellationToken cancellationToken);
    }
}
