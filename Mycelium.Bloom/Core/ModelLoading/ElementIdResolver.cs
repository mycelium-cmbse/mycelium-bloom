// ------------------------------------------------------------------------------------------------
// <copyright file="ElementIdResolver.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.ModelLoading
{
    using SysML2.NET.Dal;
    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Resolves stable element identifiers against the canonical SDK assembler cache.
    /// </summary>
    public sealed class ElementIdResolver : IElementIdResolver
    {
        /// <summary>
        /// The SDK assembler that owns canonical model identity.
        /// </summary>
        private readonly IAssembler assembler;

        /// <summary>
        /// The model loader that owns the cached model root.
        /// </summary>
        private readonly IModelLoaderService modelLoaderService;

        /// <summary>
        /// The model of the server project, or <see langword="null" /> when Bloom shows its sample model.
        /// </summary>
        private readonly IProjectModelService projectModel;

        /// <summary>
        /// Initializes a new instance of the <see cref="ElementIdResolver" /> class.
        /// </summary>
        /// <param name="modelLoaderService">The service that ensures the model session has been loaded.</param>
        /// <param name="assembler">The SDK assembler that owns the canonical model cache.</param>
        public ElementIdResolver(
            IModelLoaderService modelLoaderService,
            IAssembler assembler)
            : this(modelLoaderService, assembler, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ElementIdResolver" /> class that resolves against the server project when one is set.
        /// </summary>
        /// <param name="modelLoaderService">The service that ensures the sample model has been loaded.</param>
        /// <param name="assembler">The SDK assembler that owns the canonical model cache.</param>
        /// <param name="projectModel">The model of the server project, or <see langword="null" /> when Bloom shows its sample model.</param>
        public ElementIdResolver(
            IModelLoaderService modelLoaderService,
            IAssembler assembler,
            IProjectModelService projectModel)
        {
            ArgumentNullException.ThrowIfNull(modelLoaderService);
            ArgumentNullException.ThrowIfNull(assembler);

            this.modelLoaderService = modelLoaderService;
            this.assembler = assembler;
            this.projectModel = projectModel is { IsServerProject: true } ? projectModel : null;
        }

        /// <summary>
        /// Resolves an exact stable identifier to the canonical POCO currently owned by the SDK assembler.
        /// </summary>
        /// <param name="elementId">The stable SysML element identifier.</param>
        /// <param name="cancellationToken">Cancels model-cache inspection.</param>
        /// <returns>The unique canonical element, or <see langword="null" /> when the identifier is absent or ambiguous.</returns>
        public async ValueTask<IElement> ResolveAsync(
            string elementId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(elementId))
            {
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (this.projectModel is null)
            {
                this.modelLoaderService.LoadQuantitiesModel();
            }
            else
            {
                await this.projectModel.LoadAsync(cancellationToken);
            }

            return this.FindInCache(elementId, cancellationToken);
        }

        /// <summary>
        /// Finds the only cached element that has the given stable identifier.
        /// </summary>
        /// <param name="elementId">The stable SysML element identifier.</param>
        /// <param name="cancellationToken">Cancels model-cache inspection.</param>
        /// <returns>The unique canonical element, or <see langword="null" /> when the identifier is absent or ambiguous.</returns>
        private IElement FindInCache(string elementId, CancellationToken cancellationToken)
        {
            IElement resolvedElement = null;

            foreach (var candidate in this.assembler.Cache.Values.Select(cachedElement =>
                     {
                         cancellationToken.ThrowIfCancellationRequested();
                         return cachedElement.Value;
                     }))
            {
                if (!string.Equals(candidate.ElementId, elementId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (resolvedElement is not null)
                {
                    return null;
                }

                resolvedElement = candidate;
            }

            return resolvedElement;
        }
    }
}
