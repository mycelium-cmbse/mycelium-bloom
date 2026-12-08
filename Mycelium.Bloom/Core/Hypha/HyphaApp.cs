// ------------------------------------------------------------------------------------------------
// <copyright file="HyphaApp.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Hypha
{
    using System.Text.Json;

    /// <summary>
    /// The MCP App that shows the result of a Fabric tool in the conversation.
    /// </summary>
    /// <param name="Id">The identifier of this app in the conversation.</param>
    /// <param name="ResourceUri">The URI of the page of the app, such as <c>ui://fabric/review-batch.html</c>.</param>
    /// <param name="ToolInput">The arguments that Hypha gave to the tool.</param>
    /// <param name="ToolResult">The whole MCP result of the tool.</param>
    public sealed record HyphaApp(string Id, string ResourceUri, JsonElement ToolInput, JsonElement ToolResult);
}
