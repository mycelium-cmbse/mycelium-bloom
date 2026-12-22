// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionExtensions.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Extensions
{
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;

    /// <summary>
    /// Gives the words by which the delete project dialog tells what the deletion removes and why the deletion policy of the
    /// organization allows or blocks it.
    /// </summary>
    public static class ProjectDeletionExtensions
    {
        extension(ProjectDeletionImpact impact)
        {
            /// <summary>
            /// Gets the sentence that tells what the deletion removes and who loses access.
            /// </summary>
            public string ConsequenceText => $"The project, its {"branch".ToQuantity(impact.BranchCount)}, {"tag".ToQuantity(impact.TagCount)} and full version "
                                              + $"history will be permanently deleted. {"member".ToQuantity(impact.MemberCount)} will lose access.";

            /// <summary>
            /// Gets a value indicating whether other projects use the project.
            /// </summary>
            public bool IsUsed => impact.UsingProjects.Count > 0;

            /// <summary>
            /// Gets a value indicating whether the deletion policy of the organization refuses the deletion, because other
            /// projects use the project and the policy is not <see cref="ProjectDeletionPolicy.Unrestricted" />.
            /// </summary>
            public bool IsBlocked => impact.IsUsed && impact.Policy != ProjectDeletionPolicy.Unrestricted;

            /// <summary>
            /// Gets the title of the notice about the projects that use the project, which says whether the deletion is blocked.
            /// </summary>
            public string NoticeTitle
            {
                get
                {
                    var others = "other project".ToQuantity(impact.UsingProjects.Count);

                    return impact.IsBlocked ? $"Deletion blocked: used by {others}" : $"Used by {others}";
                }
            }

            /// <summary>
            /// Gets the text of the notice: who uses the project, and the deletion policy that applies.
            /// </summary>
            public string NoticeText
            {
                get
                {
                    var names = impact.UsingProjects.Humanize();
                    var (used, rule) = impact.Policy switch
                    {
                        ProjectDeletionPolicy.Unrestricted => ("this project", "The using projects keep working without the deleted elements."),
                        ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed => ("the latest version of this project", "Remove those usages before deleting it."),
                        _ => ("this project", "Deletion is refused while any version is used by another project.")
                    };

                    return $"{names} {(impact.UsingProjects.Count == 1 ? "uses" : "use")} {used}. Organization deletion policy: {impact.Policy.Humanize()}. {rule}";
                }
            }
        }
    }
}
