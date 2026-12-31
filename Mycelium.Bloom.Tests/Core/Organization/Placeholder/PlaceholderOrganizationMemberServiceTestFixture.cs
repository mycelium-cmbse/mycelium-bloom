// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationMemberServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Organization.Placeholder
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Options;
    using Microsoft.Extensions.Time.Testing;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.Organization.Placeholder;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class PlaceholderOrganizationMemberServiceTestFixture
    {
        private MockedDataService mockedData;

        private Organization orbitalSystems;

        [SetUp]
        public void SetUp()
        {
            this.mockedData = new MockedDataService(new FakeTimeProvider(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero)));
            this.orbitalSystems = this.mockedData.Organizations["orbital-systems"];
        }

        [TestCase(OrganizationMembershipRole.Administrator, true)]
        [TestCase(OrganizationMembershipRole.Member, false)]
        public async Task VerifyOutsideCollaboratorsAreListedForAdministratorsOnly(OrganizationMembershipRole role, bool seesCollaborators)
        {
            var service = this.CreateService(role);

            var people = await service.GetMembersAsync(this.orbitalSystems.Id, CancellationToken.None);
            var collaborators = people.Value.Where(person => person.IsPartOfOrganizations.All(member => member.OwningOrganization != this.orbitalSystems)).ToList();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(people.Value.Count - collaborators.Count, Is.EqualTo(this.orbitalSystems.InvolvedUser.Count(member => member.User.Status != ActivationStatus.Deleted)));
                Assert.That(people.Value.Any(person => person.Status == ActivationStatus.Deleted), Is.False);
                Assert.That(collaborators, seesCollaborators ? Is.Not.Empty : Is.Empty);
                Assert.That(collaborators.All(person => person.IsPartOfProjects.Any(member => member.OwningProject.OwningOrganization == this.orbitalSystems && member.IsOutsideCollaborator)), Is.True);
                Assert.That(people.Value, Is.Unique);
            }
        }

        [Test]
        public async Task VerifyPeopleKeepTheirIdentifiersFromOneLoadToTheNext()
        {
            var service = this.CreateService(OrganizationMembershipRole.Administrator);

            var first = await service.GetMembersAsync(this.orbitalSystems.Id, CancellationToken.None);
            var second = await service.GetMembersAsync(this.orbitalSystems.Id, CancellationToken.None);

            Assert.That(second.Value.Select(person => person.Id), Is.EqualTo(first.Value.Select(person => person.Id)));
        }

        [Test]
        public async Task VerifyAnUnknownOrganizationIsNotFound()
        {
            var service = this.CreateService(OrganizationMembershipRole.Administrator);

            var people = await service.GetMembersAsync(Guid.NewGuid(), CancellationToken.None);

            Assert.That(people.FirstError.Code, Is.EqualTo(ErrorCodes.NotFound));
        }

        [TestCase("member", null)]
        [TestCase("collaborator", ErrorType.NotFound)]
        [TestCase("unknown", ErrorType.NotFound)]
        public async Task VerifyARoleChangeIsEchoedForAMembershipOnly(string kind, ErrorType? expectedType)
        {
            var service = this.CreateService(OrganizationMembershipRole.Administrator);
            var people = await service.GetMembersAsync(this.orbitalSystems.Id, CancellationToken.None);
            var memberId = kind switch
            {
                "member" => this.orbitalSystems.InvolvedUser.First(member => member.Role == OrganizationMembershipRole.Administrator).User.Id,
                "collaborator" => people.Value.First(person => person.IsPartOfOrganizations.All(member => member.OwningOrganization != this.orbitalSystems)).Id,
                _ => Guid.NewGuid()
            };

            var result = await service.ChangeRoleAsync(this.orbitalSystems.Id, memberId, OrganizationMembershipRole.Member, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError ? result.FirstError.Type : (ErrorType?)null, Is.EqualTo(expectedType));
                Assert.That(result.IsError ? (OrganizationMembershipRole?)null : result.Value.Role, Is.EqualTo(expectedType is null ? OrganizationMembershipRole.Member : (OrganizationMembershipRole?)null));
                Assert.That(result.IsError ? memberId : result.Value.User.Id, Is.EqualTo(memberId));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyTheChangesOfAMemberAreEchoedAndAnUnknownPersonIsNotFound(bool isMember)
        {
            var service = this.CreateService(OrganizationMembershipRole.Administrator);
            var member = this.orbitalSystems.InvolvedUser.First(membership => membership.User.Status == ActivationStatus.Active).User;
            var memberId = isMember ? member.Id : Guid.NewGuid();

            var deactivated = await service.DeactivateMemberAsync(this.orbitalSystems.Id, memberId, CancellationToken.None);
            var reactivated = await service.ReactivateMemberAsync(this.orbitalSystems.Id, memberId, CancellationToken.None);
            var renamed = await service.UpdateAccountAsync(this.orbitalSystems.Id, memberId, "New Name", CancellationToken.None);
            var removed = await service.RemoveMemberAsync(this.orbitalSystems.Id, memberId, CancellationToken.None);
            var deleted = await service.DeleteAccountAsync(this.orbitalSystems.Id, memberId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                if (isMember)
                {
                    Assert.That((deactivated.Value.Id, deactivated.Value.Status), Is.EqualTo((memberId, ActivationStatus.Suspended)));
                    Assert.That((reactivated.Value.Id, reactivated.Value.Status), Is.EqualTo((memberId, ActivationStatus.Active)));
                    Assert.That((renamed.Value.UserName, renamed.Value.Email), Is.EqualTo(("New Name", member.Email)));
                    Assert.That((removed.Value, deleted.Value), Is.EqualTo((memberId, memberId)));
                    Assert.That(member.Status, Is.EqualTo(ActivationStatus.Active));
                }
                else
                {
                    Assert.That(new[] { deactivated.FirstError.Type, reactivated.FirstError.Type, renamed.FirstError.Type, removed.FirstError.Type, deleted.FirstError.Type }, Is.All.EqualTo(ErrorType.NotFound));
                }
            }
        }

        [Test]
        public async Task VerifyAnAccountIsCreatedAsAMemberUnlessItsEmailIsTakenOrTheOrganizationIsUnknown()
        {
            var service = this.CreateService(OrganizationMembershipRole.Administrator);
            var request = new CreateAccountRequest("Marie Laurent", "m.laurent@example.org");
            var takenEmail = this.orbitalSystems.InvolvedUser.First().User.Email.ToUpperInvariant();

            var created = await service.CreateAccountAsync(this.orbitalSystems.Id, request, CancellationToken.None);
            var taken = await service.CreateAccountAsync(this.orbitalSystems.Id, request with { Email = takenEmail }, CancellationToken.None);
            var unknown = await service.CreateAccountAsync(Guid.NewGuid(), request, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That((created.Value.UserName, created.Value.Email, created.Value.Status), Is.EqualTo(("Marie Laurent", "m.laurent@example.org", ActivationStatus.Pending)));
                Assert.That(created.Value.CreatedOn, Is.EqualTo(new DateTime(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc)));
                Assert.That(created.Value.IsPartOfOrganizations.Single().Role, Is.EqualTo(OrganizationMembershipRole.Member));
                Assert.That((taken.FirstError.Type, taken.FirstError.Field), Is.EqualTo((ErrorType.Conflict, ErrorFields.Email)));
                Assert.That(unknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
            }
        }

        private PlaceholderOrganizationMemberService CreateService(OrganizationMembershipRole role)
        {
            return new PlaceholderOrganizationMemberService(Options.Create(new OrganizationOptions { PlaceholderRole = role }), this.mockedData, new FakeTimeProvider(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero)));
        }
    }
}
