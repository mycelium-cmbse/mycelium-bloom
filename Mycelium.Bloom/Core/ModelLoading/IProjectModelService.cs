// ------------------------------------------------------------------------------------------------
// <copyright file="IProjectModelService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.ModelLoading
{
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;

    /// <summary>
    /// Holds the model of a project read from a model server, and follows its new commits.
    /// </summary>
    public interface IProjectModelService
    {
        /// <summary>
        /// Gets a value indicating whether a server project is configured; otherwise Bloom shows its sample model.
        /// </summary>
        bool IsServerProject { get; }

        /// <summary>
        /// Gets the identifier of the server project, or <see cref="Guid.Empty" /> when none is configured.
        /// </summary>
        Guid ProjectId { get; }

        /// <summary>
        /// Gets the notifications of a new model, published on the caller of <see cref="RefreshAsync" /> after the model has changed.
        /// </summary>
        IObservable<INamespace> ModelChanged { get; }

        /// <summary>
        /// Reads the project at the head of its default branch, on the first call, and starts following it.
        /// </summary>
        /// <param name="cancellationToken">Cancels the reading.</param>
        /// <returns>The root namespace of the project.</returns>
        /// <exception cref="InvalidOperationException">No server project is configured.</exception>
        Task<INamespace> LoadAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Reads the head commit again and, when it has moved, updates the model in place and publishes <see cref="ModelChanged" />.
        /// </summary>
        /// <param name="cancellationToken">Cancels the check.</param>
        /// <returns>
        /// <see langword="true" /> when the model has changed; <see langword="false" /> when it has not, when it is not loaded yet,
        /// or when the server could not be read (the failure is logged and the next check tries again).
        /// </returns>
        Task<bool> RefreshAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Tells whether an element still belongs to the project.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><see langword="true" /> when the last read of the project contains the element.</returns>
        bool Contains(IElement element);
    }
}
