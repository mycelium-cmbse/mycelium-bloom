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
    /// Holds the values of the workspace address that name the project to open, as the page reads them. The project stays text, so
    /// that a malformed identifier reaches the not found page instead of being dropped before the ViewModel sees it.
    /// </summary>
    /// <param name="Project">The identifier of the project, or <see langword="null" /> when the address names none.</param>
    /// <param name="Organization">The slug of the organization the project was opened from, or <see langword="null" />.</param>
    public sealed record WorkspaceProjectAddress(string Project, string Organization);
}
