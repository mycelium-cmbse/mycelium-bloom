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
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.SDK.REST;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Dal;

    /// <summary>
    /// Resolves stable element identifiers against the canonical SDK assembler cache.
    /// </summary>
    public sealed class ElementIdResolver : IElementIdResolver
    {
        /// <summary>The session owning canonical model identity.</summary>
        private readonly ISessionService session;

        /// <summary>The workspace that published the model.</summary>
        private readonly IWorkspaceProjectViewModel workspace;

        /// <summary>Creates a resolver limited to the currently published server model.</summary>
        /// <param name="session">The circuit session.</param>
        /// <param name="workspace">The current workspace.</param>
        /// <exception cref="ArgumentNullException">A dependency is null.</exception>
        public ElementIdResolver(ISessionService session, IWorkspaceProjectViewModel workspace)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        }

        /// <summary>
        /// Resolves an exact stable identifier to the canonical POCO currently owned by the SDK assembler.
        /// </summary>
        /// <param name="elementId">The stable SysML element identifier.</param>
        /// <param name="cancellationToken">Cancels model-cache inspection.</param>
        /// <returns>The unique canonical element, or <see langword="null" /> when the identifier is absent or ambiguous.</returns>
        /// <exception cref="OperationCanceledException">The caller cancelled the lookup.</exception>
        public async ValueTask<IElement> ResolveAsync(string elementId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(elementId) || this.workspace.ModelRoots is not { } roots)
            {
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();
            IElement match = null;
            var result = await this.session.ExecuteAsync((context, token) =>
            {
                match = this.workspace.IsCurrent(context) ? FindUnique(context.Assembler, elementId, token) : null;
                return Task.CompletedTask;
            }, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            return !result.IsError && ReferenceEquals(roots, this.workspace.ModelRoots) ? match : null;
        }

        /// <summary>Finds the only canonical object with the supplied semantic identifier.</summary>
        /// <param name="assembler">The session assembler.</param>
        /// <param name="elementId">The exact semantic identifier.</param>
        /// <param name="token">Cancels traversal of the cache.</param>
        /// <returns>The unique match, or null when absent or ambiguous.</returns>
        /// <exception cref="OperationCanceledException">The lookup was cancelled.</exception>
        private static IElement FindUnique(IAssembler assembler, string elementId, CancellationToken token)
        {
            IElement match = null;
            foreach (var element in assembler.Cache.Values.Select(entry => entry.Value))
            {
                token.ThrowIfCancellationRequested();

                if (!string.Equals(element.ElementId, elementId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (match is not null)
                {
                    return null;
                }

                match = element;
            }

            return match;
        }
    }
}
