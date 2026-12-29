// ------------------------------------------------------------------------------------------------
// <copyright file="ITransactionService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Transactions
{
    using ErrorOr;

    using Mycelium.SDK.REST;

    using ReactiveUI;

    using SysML2.NET.PSM.DTO;

    /// <summary>Submits each user action as one SDK commit on the active workspace branch.</summary>
    public interface ITransactionService : IReactiveObject, ITransactionLifetime
    {
        /// <summary>Gets whether any submission is executing or waiting in this circuit.</summary>
        bool IsCommitting { get; }

        /// <summary>Submits caller-owned changes without applying or publishing local model changes.</summary>
        /// <remarks>
        /// Queued edits require the same connection, project and branch at submission, even after navigating away and back.
        /// Once the SDK admits the command, it may finish on its original connection after retirement; Bloom returns the outcome without retrying.
        /// </remarks>
        /// <param name="changes">The SDK change set, which the caller must not mutate until completion.</param>
        /// <param name="description">The commit description supplied by the calling ViewModel.</param>
        /// <returns>The SDK result, or an error when the workspace is unavailable or no longer targets the submitted branch on the same connection.</returns>
        /// <exception cref="ObjectDisposedException">The circuit scope ended before submission began.</exception>
        Task<ErrorOr<Commit>> SubmitAsync(ChangeSet changes, string description);
    }
}
