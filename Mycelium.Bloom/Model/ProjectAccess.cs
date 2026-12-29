// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectAccess.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>
    /// Tells what the current account may do with one project, so that the menu of its row offers only that.
    /// </summary>
    /// <remarks>
    /// The SDK does not yet give the role of the current account in a project; this record is replaced when it does.
    /// </remarks>
    /// <param name="ProjectId">The identifier of the project.</param>
    /// <param name="CanChangeLifecycle">Whether the account may move the project to another lifecycle state.</param>
    /// <param name="CanDelete">Whether the account may delete the project.</param>
    public sealed record ProjectAccess(Guid ProjectId, bool CanChangeLifecycle, bool CanDelete);
}
