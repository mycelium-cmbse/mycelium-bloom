// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionPolicyExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Provides the words of a <see cref="ProjectDeletionPolicy" />.
    /// </summary>
    public static class ProjectDeletionPolicyExtensions
    {
        extension(ProjectDeletionPolicy policy)
        {
            /// <summary>
            /// Gets the label of the policy, the same in the settings that choose it and in the dialog that applies it.
            /// </summary>
            public string Label => policy switch
            {
                ProjectDeletionPolicy.Unrestricted => "Allow deletion",
                ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed => "Block while key versions are used",
                _ => "Block while any version is used"
            };
        }
    }
}
