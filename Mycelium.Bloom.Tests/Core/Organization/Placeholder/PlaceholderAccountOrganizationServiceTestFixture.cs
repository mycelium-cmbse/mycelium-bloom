// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderAccountOrganizationServiceTestFixture.cs" company="Starion Group S.A.">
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

    using Microsoft.Extensions.Options;
    using Microsoft.Extensions.Time.Testing;

    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Core.Organization.Placeholder;
    using Mycelium.Bloom.Model;
    using Mycelium.SDK;

    [TestFixture]
    public sealed class PlaceholderAccountOrganizationServiceTestFixture
    {
        private static readonly string[] ExpectedSlugs = ["orbital-systems", "payload-lab", "heritage-avionics"];

        private MockedDataService mockedData;

        private OrganizationOptions options;

        private PlaceholderAccountOrganizationService service;

        [SetUp]
        public void SetUp()
        {
            this.mockedData = new MockedDataService(new FakeTimeProvider(new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero)));
            this.options = new OrganizationOptions();
            this.service = new PlaceholderAccountOrganizationService(Options.Create(this.options), this.mockedData);
        }

        [Test]
        public async Task VerifyTheOrganizationsAreThoseOfTheCurrentUserWithTheRoleOfItsMembership()
        {
            var launch = this.mockedData.Organizations["launch-partners"];
            launch.InvolvedUser.Remove(launch.InvolvedUser.Single(member => member.User.Id == this.mockedData.CurrentUser.Id));

            var organizations = await this.service.GetAccountOrganizationsAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(organizations.Value.Select(organization => organization.Slug), Is.EquivalentTo(ExpectedSlugs));
                Assert.That(organizations.Value.Single(organization => organization.Slug == "orbital-systems").Role, Is.EqualTo(OrganizationMembershipRole.Administrator));
                Assert.That(organizations.Value.Single(organization => organization.Slug == "payload-lab").Role, Is.EqualTo(OrganizationMembershipRole.Member));
            }
        }

        [Test]
        public async Task VerifyTheFirstRunGivesNoOrganization()
        {
            this.options.PlaceholderFirstRun = true;

            var organizations = await this.service.GetAccountOrganizationsAsync(CancellationToken.None);

            Assert.That(organizations.Value, Is.Empty);
        }

        [Test]
        public async Task VerifyACreatedOrganizationIsAdministeredByTheCurrentUserAndATakenSlugIsRefused()
        {
            var created = await this.service.CreateOrganizationAsync(new CreateOrganizationRequest("Deep Space Lab", "deep-space-lab", "Mission studies"), CancellationToken.None);
            var refused = await this.service.CreateOrganizationAsync(new CreateOrganizationRequest("Orbital", "Orbital-Systems", string.Empty), CancellationToken.None);
            var organizations = await this.service.GetAccountOrganizationsAsync(CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That((created.Value.Organization.Name, created.Value.Organization.Description, created.Value.Slug, created.Value.Role), Is.EqualTo(("Deep Space Lab", "Mission studies", "deep-space-lab", OrganizationMembershipRole.Administrator)));
                Assert.That(created.Value.Organization.InvolvedUser.Single().User, Is.SameAs(this.mockedData.CurrentUser));
                Assert.That(refused.FirstError, Is.EqualTo(OrganizationErrors.SlugTaken));
                Assert.That(organizations.Value.Select(organization => organization.Slug), Has.None.EqualTo("deep-space-lab"));
            }
        }
    }
}
