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
        [TestCase(OrganizationMembershipRole.Owner, true)]
        [TestCase(OrganizationMembershipRole.Administrator, true)]
        [TestCase(OrganizationMembershipRole.Member, false)]
        [TestCase((OrganizationMembershipRole)99, false)]
        public void VerifyOnlyTheOwnerAndTheAdministratorsAdministerTheOrganization(OrganizationMembershipRole role, bool expected)
        {
            Assert.That(role.IsAdministrator, Is.EqualTo(expected));
        }
    }
}
