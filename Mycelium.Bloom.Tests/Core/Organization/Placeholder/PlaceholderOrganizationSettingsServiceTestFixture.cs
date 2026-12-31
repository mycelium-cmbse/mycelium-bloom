// ------------------------------------------------------------------------------------------------
// <copyright file="PlaceholderOrganizationSettingsServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Organization.Placeholder
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.Organization.Placeholder;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;

    [TestFixture]
    public sealed class PlaceholderOrganizationSettingsServiceTestFixture
    {
        private MockedDataService mockedData;

        private PlaceholderOrganizationSettingsService service;

        [SetUp]
        public void SetUp()
        {
            this.mockedData = new MockedDataService(TimeProvider.System);
            this.service = new PlaceholderOrganizationSettingsService(Options.Create(new OrganizationOptions { PlaceholderDeletionPolicy = ProjectDeletionPolicy.Unrestricted }), this.mockedData);
        }

        [TestCase("orbital-systems", true)]
        [TestCase("payload-lab", false)]
        public async Task VerifyTheSettingsReadThePolicyAndTheOptions(string slug, bool membersCanCreateProjects)
        {
            var settings = await this.service.GetSettingsAsync(this.mockedData.Organizations[slug].Id, CancellationToken.None);

            Assert.That(settings.Value, Is.EqualTo(new OrganizationSettings(membersCanCreateProjects, ProjectDeletionPolicy.Unrestricted, true, TimeSpan.FromDays(7))));
        }

        [Test]
        public async Task VerifyAnUpdateChangesTheGivenValuesAndKeepsTheOthers()
        {
            var organizationId = this.mockedData.Organizations["payload-lab"].Id;

            var policy = await this.service.UpdateSettingsAsync(organizationId, new UpdateOrganizationSettingsRequest { MembersCanCreateProjects = true }, CancellationToken.None);
            var defaults = await this.service.UpdateSettingsAsync(organizationId, new UpdateOrganizationSettingsRequest { DeletionPolicy = ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, BranchingEnabled = false }, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(policy.Value, Is.EqualTo(new OrganizationSettings(true, ProjectDeletionPolicy.Unrestricted, true, TimeSpan.FromDays(7))));
                Assert.That(defaults.Value, Is.EqualTo(new OrganizationSettings(false, ProjectDeletionPolicy.BlockedWhenAnyVersionUsed, false, TimeSpan.FromDays(7))));
            }
        }

        [Test]
        public async Task VerifyAnUnknownOrganizationIsNotFound()
        {
            var read = await this.service.GetSettingsAsync(Guid.NewGuid(), CancellationToken.None);
            var update = await this.service.UpdateSettingsAsync(Guid.NewGuid(), new UpdateOrganizationSettingsRequest(), CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(read.FirstError.Type, Is.EqualTo(ErrorType.NotFound));
                Assert.That(update.FirstError.Code, Is.EqualTo(ErrorCodes.NotFound));
            }
        }
    }
}
