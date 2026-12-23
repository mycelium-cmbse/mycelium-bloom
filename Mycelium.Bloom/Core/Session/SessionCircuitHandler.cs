// ------------------------------------------------------------------------------------------------
// <copyright file="SessionCircuitHandler.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Session
{
    using Microsoft.AspNetCore.Components.Server.Circuits;

    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.SDK.REST;

    /// <summary>Closes the shared SDK connection when its Blazor circuit ends, not during transient disconnects.</summary>
    public sealed class SessionCircuitHandler : CircuitHandler
    {
        /// <summary>The SDK owner of the circuit's server connection.</summary>
        private readonly ISessionService session;

        /// <summary>The shutdown boundary of the circuit's existing transaction owner.</summary>
        private readonly ITransactionLifetime transactions;

        /// <summary>Creates the circuit-lifetime boundary for the shared SDK session.</summary>
        /// <param name="session">The circuit's SDK session service.</param>
        /// <param name="transactions">The circuit's shared transaction lifetime.</param>
        /// <exception cref="ArgumentNullException">A required dependency is null.</exception>
        public SessionCircuitHandler(ISessionService session, ITransactionLifetime transactions)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.transactions = transactions ?? throw new ArgumentNullException(nameof(transactions));
        }

        /// <summary>Waits for transaction cleanup before closing the connection and releasing its server model.</summary>
        /// <param name="circuit">The circuit that has ended.</param>
        /// <param name="cancellationToken">The framework token, which cannot bypass transaction cleanup.</param>
        /// <returns>The completion of transaction cleanup and session closure.</returns>
        public override async Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            try
            {
                await this.transactions.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                this.session.Close();
            }
        }
    }
}
