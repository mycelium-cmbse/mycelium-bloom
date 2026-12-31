// ------------------------------------------------------------------------------------------------
// <copyright file="IOrganizationSettingsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.ComponentModel;

    using ErrorOr;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Describes the settings page of an organization: it reads the settings once and holds the cards that edit them.
    /// </summary>
    public interface IOrganizationSettingsViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether the settings are being read.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors of the last read. The list is empty when it succeeded.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }

        /// <summary>
        /// Gets the policies, or <see langword="null" /> until the settings are read.
        /// </summary>
        IOrganizationPoliciesViewModel Policies { get; }

        /// <summary>
        /// Gets the project defaults, or <see langword="null" /> until the settings are read.
        /// </summary>
        IProjectDefaultsViewModel ProjectDefaults { get; }

        /// <summary>
        /// Gets the command that reads the settings again after a failure.
        /// </summary>
        ReactiveCommand<RxVoid, RxVoid> RetryCommand { get; }
    }
}
