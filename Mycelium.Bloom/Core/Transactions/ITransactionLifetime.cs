// ------------------------------------------------------------------------------------------------
// <copyright file="ITransactionLifetime.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Transactions
{
    /// <summary>Coordinates circuit shutdown with the existing transaction owner.</summary>
    public interface ITransactionLifetime
    {
        /// <summary>Stops admission and waits until all accepted submissions have left the SDK boundary.</summary>
        /// <returns>The completion of transaction cleanup, without closing the shared session.</returns>
        Task StopAsync();
    }
}
