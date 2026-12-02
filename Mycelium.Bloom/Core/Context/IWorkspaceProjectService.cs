// ------------------------------------------------------------------------------------------------
// <copyright file="IWorkspaceProjectService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Context
{
    /// <summary>
    /// Tells which project the workspace has open, so that the ViewModels never read the browser address themselves.
    /// </summary>
    public interface IWorkspaceProjectService
    {
        /// <summary>
        /// Gets the identifier of the project named by the workspace address, or <see langword="null" /> when the address names none.
        /// </summary>
        string ProjectId { get; }
    }
}
