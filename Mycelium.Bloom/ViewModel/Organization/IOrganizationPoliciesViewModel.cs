// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationPoliciesViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes the policies of an organization, each saved as soon as it is switched.
    /// </summary>
    public interface IOrganizationPoliciesViewModel : ISettingsSectionViewModel
    {
        /// <summary>
        /// Gets a value indicating whether an organization member may create projects (SSS-OA-ROLE-PQH).
        /// </summary>
        bool MembersCanCreateProjects { get; }

        /// <summary>
        /// Gets the command that saves whether an organization member may create projects.
        /// </summary>
        ReactiveCommand<bool, RxVoid> ChangeMembersCanCreateProjectsCommand { get; }
    }
}
