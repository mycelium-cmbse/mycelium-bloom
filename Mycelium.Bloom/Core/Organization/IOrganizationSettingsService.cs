// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationSettingsService.cs" company="Starion Group S.A.">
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
    /// Reads and changes the settings of an organization. Every answer is an <see cref="ErrorOr{TValue}" />: a refusal is a
    /// typed error, never an exception.
    /// </summary>
    /// <remarks>
    /// Shaped for the Fabric API: every method is asynchronous and cancellable, and the answers carry no view concern.
    /// </remarks>
    public interface IOrganizationSettingsService
    {
        /// <summary>
        /// Gets the settings of an organization.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The settings, or an error: <see cref="ErrorCodes.NotFound" /> when the organization does not exist and
        /// <see cref="ErrorCodes.Unavailable" /> when they cannot be retrieved.
        /// </returns>
        Task<ErrorOr<OrganizationSettings>> GetSettingsAsync(Guid organizationId, CancellationToken cancellationToken);

        /// <summary>
        /// Changes the given settings of an organization and keeps the others.
        /// </summary>
        /// <param name="organizationId">The identifier of the organization.</param>
        /// <param name="request">The values to change.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>
        /// The settings as saved, or an error: <see cref="ErrorCodes.NotFound" /> when the organization does not exist,
        /// <see cref="ErrorCodes.Forbidden" /> when the account may not change its settings and
        /// <see cref="ErrorCodes.Unavailable" /> when they cannot be saved. The description is shown to the user.
        /// </returns>
        Task<ErrorOr<OrganizationSettings>> UpdateSettingsAsync(Guid organizationId, UpdateOrganizationSettingsRequest request, CancellationToken cancellationToken);
    }
}
