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
    /// Provides the organizations that the current account belongs to, and creates one for it. Every answer is an <see cref="ErrorOr{TValue}" />: a
    /// failure is a typed error, never an exception.
    /// </summary>
    /// <remarks>
    /// Shaped for the Fabric API: the methods are asynchronous and cancellable, and the list is returned whole, which the view pages.
    /// </remarks>
    public interface IAccountOrganizationService
    {
        /// <summary>
        /// Gets the organizations that the current account belongs to.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The organizations, or the error that tells why they cannot be returned.</returns>
        Task<ErrorOr<IReadOnlyList<AccountOrganization>>> GetAccountOrganizationsAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Creates an organization, of which the current account becomes the Organization Administrator.
        /// </summary>
        /// <param name="request">The organization to create.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The created organization with the role of the account in it, or an error: <see cref="ErrorCodes.Conflict" /> for a slug
        /// already used and <see cref="ErrorCodes.Validation" /> for a malformed one, whose field is named in the metadata.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="request" /> is <see langword="null" />.</exception>
        Task<ErrorOr<AccountOrganization>> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken);
    }
}
