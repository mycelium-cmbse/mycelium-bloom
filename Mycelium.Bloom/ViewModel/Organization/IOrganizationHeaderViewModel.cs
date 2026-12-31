// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationHeaderViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.ComponentModel;

    using Mycelium.Bloom.Model;

    /// <summary>
    /// Defines the reactive state of the header of the account, organization and installation administration pages.
    /// </summary>
    public interface IOrganizationHeaderViewModel : INotifyPropertyChanged
    {
        /// <summary>
        /// Gets what the header displays. It follows the organization context and never shows a stale organization.
        /// </summary>
        OrganizationHeaderPresentation Presentation { get; }
    }
}
