// ------------------------------------------------------------------------------------------------
// <copyright file="MemberAccessDialog.razor.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Molecules.MemberAccessDialog
{
    /// <summary>
    /// Shows the confirmation that deactivates or reactivates a member of the organization.
    /// </summary>
    public sealed partial class MemberAccessDialog
    {
        /// <summary>
        /// Gets the verb of the change, which the title and the button show.
        /// </summary>
        private string Verb => this.ViewModel.IsReactivation ? "Reactivate" : "Deactivate";
    }
}
