// ------------------------------------------------------------------------------------------------
// <copyright file="NewProjectRequest.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model
{
    /// <summary>
    /// Describes a project to create in an organization. Following the Systems Modeling API (clause 7.2.1
    /// <c>createProject</c>), a project is created with a name and an optional description; the default branch, the mode
    /// and branching are Mycelium extensions.
    /// </summary>
    /// <remarks>This placeholder transfer object will be replaced by the request of the Fabric API.</remarks>
    /// <param name="Name">The name of the project.</param>
    /// <param name="Description">The description of the project, possibly empty.</param>
    /// <param name="Mode">The project mode.</param>
    /// <param name="BranchingEnabled">A value indicating whether branching is on for the project.</param>
    /// <param name="DefaultBranch">The name of the default branch.</param>
    public sealed record NewProjectRequest(string Name, string Description, ProjectMode Mode, bool BranchingEnabled, string DefaultBranch);
}
