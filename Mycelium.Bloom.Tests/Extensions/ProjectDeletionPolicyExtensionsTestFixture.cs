// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectDeletionPolicyExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Enum;

    [TestFixture]
    public sealed class ProjectDeletionPolicyExtensionsTestFixture
    {
        [Test]
        public void VerifyLabel()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ProjectDeletionPolicy.Unrestricted.Label, Is.EqualTo("Allow deletion"));
                Assert.That(ProjectDeletionPolicy.BlockedWhenKeyVersionsUsed.Label, Is.EqualTo("Block while key versions are used"));
                Assert.That(ProjectDeletionPolicy.BlockedWhenAnyVersionUsed.Label, Is.EqualTo("Block while any version is used"));
            }
        }
    }
}
