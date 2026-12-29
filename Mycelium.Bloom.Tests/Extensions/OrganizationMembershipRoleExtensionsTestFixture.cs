// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationMembershipRoleExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK;

    [TestFixture]
    public sealed class OrganizationMembershipRoleExtensionsTestFixture
    {
        [Test]
        public void VerifyIsAdministrator()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(OrganizationMembershipRole.Owner.IsAdministrator, Is.True);
                Assert.That(OrganizationMembershipRole.Administrator.IsAdministrator, Is.True);
                Assert.That(OrganizationMembershipRole.Member.IsAdministrator, Is.False);
                Assert.That(((OrganizationMembershipRole)99).IsAdministrator, Is.False);
            }
        }
    }
}
