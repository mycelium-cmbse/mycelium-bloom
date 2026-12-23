// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionPolicy.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Model.Enum
{
    /// <summary>
    /// Defines when the projects of an organization may be deleted while other projects use them, after the three
    /// behaviours of deleteProject in the OMG Systems Modeling API (clause 7.2.1).
    /// </summary>
    /// <remarks>
    /// Provisional type of Bloom: the Mycelium SDK has no deletion policy yet; it is replaced when it does.
    /// </remarks>
    public enum ProjectDeletionPolicy
    {
        /// <summary>
        /// A project may be deleted whether other projects use it or not; the using projects keep working without the
        /// deleted elements.
        /// </summary>
        Unrestricted,

        /// <summary>
        /// A project may be deleted only while no other project uses its key versions, such as the latest tag and the
        /// default branch. This is the default policy of an organization.
        /// </summary>
        BlockedWhenKeyVersionsUsed,

        /// <summary>
        /// A project may be deleted only while no other project uses any of its versions.
        /// </summary>
        BlockedWhenAnyVersionUsed
    }
}
