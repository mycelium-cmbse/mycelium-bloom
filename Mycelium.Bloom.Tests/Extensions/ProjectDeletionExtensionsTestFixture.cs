// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;

    [TestFixture]
    public sealed class ProjectDeletionExtensionsTestFixture
    {
        private static readonly string[] OneUser = ["Aurora Orbiter"];

        private static readonly string[] TwoUsers = ["Aurora Orbiter", "Ocean Survey"];

        [TestCase(ProjectDeletionPolicy.Unrestricted, 0, false, "Used by 0 other projects", null)]
        [TestCase(ProjectDeletionPolicy.Unrestricted, 1, false, "Used by 1 other project", "Aurora Orbiter uses this project.")]
        [TestCase(ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, 0, false, "Used by 0 other projects", null)]
        [TestCase(ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed, 2, true, "Deletion blocked: used by 2 other projects", "Aurora Orbiter and Ocean Survey use the latest version of this project.")]
        [TestCase(ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, 1, true, "Deletion blocked: used by 1 other project", "Aurora Orbiter uses this project.")]
        public void VerifyThePolicyBlocksOnlyAUsedProject(ProjectDeletionPolicy policy, int users, bool expectedBlocked, string expectedTitle, string expectedStart)
        {
            var impact = new ProjectDeletionImpact(2, 8, 4, users switch { 0 => [], 1 => OneUser, _ => TwoUsers }, policy);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(impact.IsUsed, Is.EqualTo(users > 0));
                Assert.That(impact.IsBlocked, Is.EqualTo(expectedBlocked));
                Assert.That(impact.NoticeTitle, Is.EqualTo(expectedTitle));

                if (expectedStart is not null)
                {
                    Assert.That(impact.NoticeText, Does.StartWith(expectedStart));
                }
            }
        }
    }
}
