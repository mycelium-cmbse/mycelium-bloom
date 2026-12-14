// ------------------------------------------------------------------------------------------------
// <copyright file="ServerProjectReader.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.ModelLoading
{
    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;

    using SySML2.NET.REST;
    using SysML2.NET.Serializer.Json;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    /// <summary>
    /// Reads the configured project through the REST client of SysML2.NET.
    /// </summary>
    public sealed class ServerProjectReader : IServerProjectReader, IDisposable
    {
        /// <summary>
        /// The REST client of SysML2.NET, which reads the server through the HTTP client of this reader.
        /// </summary>
        private readonly RestClient client;

        /// <summary>
        /// The server project settings.
        /// </summary>
        private readonly ServerModelOptions options;

        /// <summary>
        /// Keeps the client opened once, and the default branch read once.
        /// </summary>
        private readonly SemaphoreSlim gate = new(1, 1);

        /// <summary>
        /// The identifier of the default branch of the project, read on the first request.
        /// </summary>
        private Guid? defaultBranchId;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerProjectReader" /> class.
        /// </summary>
        /// <param name="httpClient">The HTTP client that reaches the model server.</param>
        /// <param name="deSerializer">The JSON deserializer of SysML2.NET.</param>
        /// <param name="serializer">The JSON serializer of SysML2.NET.</param>
        /// <param name="options">The server project settings.</param>
        /// <param name="loggerFactory">The logger factory of the REST client.</param>
        public ServerProjectReader(HttpClient httpClient, IDeSerializer deSerializer, ISerializer serializer, IOptions<ServerModelOptions> options, ILoggerFactory loggerFactory)
        {
            ArgumentNullException.ThrowIfNull(httpClient);
            ArgumentNullException.ThrowIfNull(deSerializer);
            ArgumentNullException.ThrowIfNull(serializer);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(loggerFactory);

            this.client = new RestClient(httpClient, deSerializer, serializer, loggerFactory);
            this.options = options.Value;
        }

        /// <summary>
        /// Reads the head commit of the default branch of the project.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The identifier of the head commit.</returns>
        /// <exception cref="InvalidOperationException">The server has no such project.</exception>
        public async Task<Guid> ReadHeadAsync(CancellationToken cancellationToken)
        {
            var branchId = await this.GetDefaultBranchIdAsync(cancellationToken);
            var branch = (await this.client.RequestBranches(this.options.Project, branchId, null, cancellationToken)).Single();

            return branch.Head;
        }

        /// <summary>
        /// Reads all the elements of the project at a commit.
        /// </summary>
        /// <param name="commitId">The identifier of the commit.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The element DTOs of the project at that commit.</returns>
        public async Task<IReadOnlyList<DtoElement>> ReadElementsAsync(Guid commitId, CancellationToken cancellationToken)
        {
            await this.GetDefaultBranchIdAsync(cancellationToken);

            return [.. await this.client.RequestElements(this.options.Project, commitId, null, null, cancellationToken)];
        }

        /// <summary>
        /// Releases the gate of the reader.
        /// </summary>
        public void Dispose()
        {
            this.gate.Dispose();
        }

        /// <summary>
        /// Opens the client and reads the default branch of the project, once.
        /// </summary>
        /// <param name="cancellationToken">Cancels the requests.</param>
        /// <returns>The identifier of the default branch.</returns>
        /// <exception cref="InvalidOperationException">The server has no such project.</exception>
        private async Task<Guid> GetDefaultBranchIdAsync(CancellationToken cancellationToken)
        {
            await this.gate.WaitAsync(cancellationToken);

            try
            {
                if (this.defaultBranchId is null)
                {
                    // The client adds "/projects" to the address as it is: a final slash would double it.
                    await this.client.Open(string.Empty, string.Empty, this.options.Server.AbsoluteUri.TrimEnd('/'), cancellationToken);

                    var project = (await this.client.RequestProjects(this.options.Project, null, cancellationToken)).SingleOrDefault()
                                  ?? throw new InvalidOperationException($"The model server has no project {this.options.Project}.");

                    this.defaultBranchId = project.DefaultBranch;
                }

                return this.defaultBranchId.Value;
            }
            finally
            {
                this.gate.Release();
            }
        }
    }
}
