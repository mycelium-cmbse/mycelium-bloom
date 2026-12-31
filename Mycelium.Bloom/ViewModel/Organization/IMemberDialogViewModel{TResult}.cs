// ------------------------------------------------------------------------------------------------
// <copyright file="IMemberDialogViewModel{TResult}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    /// <summary>
    /// Describes a dialog that acts on a member of the organization of the page.
    /// </summary>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public interface IMemberDialogViewModel<out TResult> : IFormDialogViewModel<MemberRowViewModel, TResult>
    {
        /// <summary>
        /// Gets the name of the organization that the person is a member of.
        /// </summary>
        string OrganizationName { get; }
    }
}
