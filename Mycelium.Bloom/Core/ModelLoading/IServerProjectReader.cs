// ------------------------------------------------------------------------------------------------
// <copyright file="IServerProjectReader.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.ModelLoading
{
    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;

    /// <summary>
    /// Reads the project configured in <see cref="Configuration.ServerModelOptions" /> from its model server.
    /// </summary>
    public interface IServerProjectReader
    {
        /// <summary>
        /// Reads the head commit of the default branch of the project.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The identifier of the head commit.</returns>
        Task<Guid> ReadHeadAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Reads all the elements of the project at a commit.
        /// </summary>
        /// <param name="commitId">The identifier of the commit.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The element DTOs of the project at that commit.</returns>
        Task<IReadOnlyList<DtoElement>> ReadElementsAsync(Guid commitId, CancellationToken cancellationToken);
    }
}
