// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectAddress.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Workspace
{
    /// <summary>
    /// Holds the project and organization that the workspace layout reads from the address.
    /// The project identifier stays text so the ViewModel can distinguish a malformed identifier from an absent one.
    /// </summary>
    /// <param name="Project">The identifier of the project, or <see langword="null" /> when the address names none.</param>
    /// <param name="Organization">The slug of the organization the project was opened from, or <see langword="null" />.</param>
    public sealed record WorkspaceProjectAddress(string Project, string Organization);
}
