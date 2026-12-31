// ------------------------------------------------------------------------------------------------
// <copyright file="MemberRowViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Organization
{
    using System;

    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class MemberRowViewModelTestFixture
    {
        [TestCase(OrganizationMembershipRole.Member, ActivationStatus.Active, true, false, true, true, true, false)]
        [TestCase(OrganizationMembershipRole.Administrator, ActivationStatus.Suspended, true, false, true, true, false, true)]
        [TestCase(OrganizationMembershipRole.Member, ActivationStatus.Archived, true, false, true, true, false, true)]
        [TestCase(OrganizationMembershipRole.Member, ActivationStatus.Pending, true, false, true, true, false, false)]
        [TestCase(OrganizationMembershipRole.Administrator, ActivationStatus.Active, true, true, true, false, false, false)]
        [TestCase(OrganizationMembershipRole.Owner, ActivationStatus.Active, true, false, true, false, false, false)]
        [TestCase(OrganizationMembershipRole.Member, ActivationStatus.Active, false, false, false, false, false, false)]
        [TestCase(null, ActivationStatus.Active, true, false, false, false, false, false)]
        public void VerifyTheRightsTheRoleAndTheStatusDecideWhatCanChange(OrganizationMembershipRole? role, ActivationStatus status, bool canManageMembers, bool isOwnRow, bool canEdit, bool canManageAccess, bool canDeactivate, bool canReactivate)
        {
            var organization = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            var user = role is { } held ? MemberTestData.CreateMember(organization, "Hanna Weber", held, status, DateTime.UnixEpoch, null) : MemberTestData.CreateOutsideCollaborator(new Organization { Id = Guid.NewGuid() }, "Priya Nair", DateTime.UnixEpoch, null);
            var row = new MemberRowViewModel(user, organization.Id, DateTimeOffset.UnixEpoch, new MemberRights(CanManageMembers: canManageMembers, CurrentAccountId: isOwnRow ? user.Id : Guid.NewGuid()));

            Assert.That((row.CanEditAccount, row.CanManageAccess, row.CanDeactivate, row.CanReactivate), Is.EqualTo((canEdit, canManageAccess, canDeactivate, canReactivate)));
        }
    }
}
