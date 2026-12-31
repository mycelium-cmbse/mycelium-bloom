// ------------------------------------------------------------------------------------------------
// <copyright file="ISettingsSectionViewModel.cs" company="Starion Group S.A.">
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

    /// <summary>
    /// Describes what every card of the organization settings shares: whether a change is being saved and why the last one
    /// failed.
    /// </summary>
    public interface ISettingsSectionViewModel : IDisposable, INotifyPropertyChanged
    {
        /// <summary>
        /// Gets a value indicating whether a change is being saved.
        /// </summary>
        bool IsBusy { get; }

        /// <summary>
        /// Gets the errors of the last save. The list is empty when it succeeded.
        /// </summary>
        IReadOnlyList<Error> Errors { get; }
    }
}
