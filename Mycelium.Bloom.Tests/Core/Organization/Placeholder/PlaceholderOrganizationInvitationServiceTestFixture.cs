// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationInvitationServiceTestFixture.cs" company="Starion Group S.A.">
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
    using Mycelium.Bloom.Model;
    using Mycelium.SDK;

    [TestFixture]
    public sealed class PlaceholderOrganizationInvitationServiceTestFixture
    {
        private static readonly string[] ExpectedIdentities = ["l.moreau", "a.nowak@example.org"];

        private FakeTimeProvider timeProvider;

        private MockedDataService mockedData;

        private PlaceholderOrganizationInvitationService service;

        [SetUp]
        public void SetUp()
        {
            this.timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero));
            this.mockedData = new MockedDataService(this.timeProvider);
            this.service = new PlaceholderOrganizationInvitationService(this.mockedData, this.timeProvider, Options.Create(new OrganizationOptions()));
        }

        [Test]
        public async Task VerifyExpiredInvitationsAreDroppedAndTheMostRecentComesFirst()
        {
            var organization = this.mockedData.Organizations["orbital-systems"];

            var result = await this.service.GetPendingInvitationsAsync(organization.Id, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value.Select(invitation => invitation.InvitedIdentity), Is.EqualTo(ExpectedIdentities));
                Assert.That(result.Value.All(invitation => invitation.SentBy.IsPartOfOrganizations.Any(member => member.OwningOrganization == organization && member.Role == OrganizationMembershipRole.Administrator)), Is.True);
                Assert.That(result.Value.All(invitation => invitation.Role == OrganizationMembershipRole.Member), Is.True);
                Assert.That(result.Value[0].SentOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime.AddHours(-5)));
                Assert.That(result.Value[0].ExpiresOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime.AddDays(7)));
            }
        }

        [Test]
        public async Task VerifyAnOrganizationWithoutAdministratorHasNoInvitationAndAnUnknownOneIsNotFound()
        {
            var empty = await this.service.GetPendingInvitationsAsync(this.mockedData.Organizations["heritage-avionics"].Id, CancellationToken.None);
            var unknown = await this.service.GetPendingInvitationsAsync(Guid.NewGuid(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(empty.Value, Is.Empty);
                Assert.That(unknown.FirstError.Code, Is.EqualTo(ErrorCodes.NotFound));
            }
        }

        [TestCase("new.person@example.org", true, null)]
        [TestCase("new.person@example.org", false, ErrorCodes.NotFound)]
        public async Task VerifyAnInvitationIsEchoedOrNotFound(string identity, bool knownOrganization, string expectedCode)
        {
            var organizationId = knownOrganization ? this.mockedData.Organizations["orbital-systems"].Id : Guid.NewGuid();

            var result = await this.service.InviteMemberAsync(organizationId, new InviteMemberRequest(identity, string.Empty), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError ? result.FirstError.Code : null, Is.EqualTo(expectedCode));

                if (!result.IsError)
                {
                    Assert.That(result.Value.InvitedIdentity, Is.EqualTo(identity));
                    Assert.That(result.Value.Role, Is.EqualTo(OrganizationMembershipRole.Member));
                    Assert.That(result.Value.SentBy, Is.SameAs(this.mockedData.CurrentUser));
                    Assert.That(result.Value.ExpiresOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime.AddDays(7)));
                }
            }
        }

        [Test]
        public async Task VerifyAPendingInvitationIsResentOrCancelledAndAnUnknownOneIsNotFound()
        {
            var organization = this.mockedData.Organizations["orbital-systems"];
            var pending = (await this.service.GetPendingInvitationsAsync(organization.Id, CancellationToken.None)).Value[0].Id;
            this.timeProvider.Advance(TimeSpan.FromHours(1));

            var resent = await this.service.ResendInvitationAsync(pending, CancellationToken.None);
            var cancelled = await this.service.CancelInvitationAsync(pending, CancellationToken.None);
            var resentUnknown = await this.service.ResendInvitationAsync(Guid.NewGuid(), CancellationToken.None);
            var cancelledUnknown = await this.service.CancelInvitationAsync(Guid.NewGuid(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resent.Value.Id, Is.EqualTo(pending));
                Assert.That(resent.Value.SentOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime));
                Assert.That(resent.Value.ExpiresOn, Is.EqualTo(this.timeProvider.GetUtcNow().UtcDateTime.AddDays(7)));
                Assert.That(cancelled.Value, Is.EqualTo(pending));
                Assert.That(resentUnknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
                Assert.That(cancelledUnknown.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
            }
        }
    }
}
