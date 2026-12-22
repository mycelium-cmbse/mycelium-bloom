// ------------------------------------------------------------------------------------------------
// <copyright file="IAccountOrganizationService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Organization
{
    using ErrorOr;

    using Mycelium.Bloom.Model;

    /// <summary>
    /// Provides the organizations that the current account belongs to. Every answer is an <see cref="ErrorOr{TValue}" />: a
    /// failure is a typed error, never an exception.
    /// </summary>
    /// <remarks>
    /// Shaped for the Fabric API: the method is asynchronous and cancellable, and returns the whole list, which the view pages.
    /// </remarks>
    public interface IAccountOrganizationService
    {
        /// <summary>
        /// Gets the organizations that the current account belongs to.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The organizations, or the error that tells why they cannot be returned.</returns>
        Task<ErrorOr<IReadOnlyList<AccountOrganization>>> GetAccountOrganizationsAsync(CancellationToken cancellationToken);
    }
}
