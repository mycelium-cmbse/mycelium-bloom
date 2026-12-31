// ------------------------------------------------------------------------------------------------
// <copyright file="SettingsSectionFactories.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using Mycelium.Bloom.Model;

    /// <summary>
    /// Builds the cards of the organization settings from the settings that the page read.
    /// </summary>
    /// <param name="Policies">Builds the policies.</param>
    /// <param name="ProjectDefaults">Builds the project defaults.</param>
    public sealed record SettingsSectionFactories(Func<OrganizationSettings, IOrganizationPoliciesViewModel> Policies, Func<OrganizationSettings, IProjectDefaultsViewModel> ProjectDefaults);
}
