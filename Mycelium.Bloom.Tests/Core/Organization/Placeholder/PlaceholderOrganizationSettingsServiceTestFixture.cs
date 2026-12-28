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

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.MockedData;
    using Mycelium.Bloom.Core.Organization.Placeholder;

    [TestFixture]
    public sealed class PlaceholderOrganizationSettingsServiceTestFixture
    {
        private MockedDataService mockedData;

        private PlaceholderOrganizationSettingsService service;

        [SetUp]
        public void SetUp()
        {
            this.mockedData = new MockedDataService(TimeProvider.System);
            this.service = new PlaceholderOrganizationSettingsService(this.mockedData);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyTheSettingsOfAKnownOrganizationTurnBranchingOn(bool known)
        {
            var organizationId = known ? this.mockedData.Organizations["orbital-systems"].Id : Guid.NewGuid();

            var settings = await this.service.GetSettingsAsync(organizationId, CancellationToken.None);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.IsError, Is.EqualTo(!known));
                Assert.That(known ? settings.Value.BranchingEnabled : settings.FirstError.Code == ErrorCodes.NotFound, Is.True);
            }
        }
    }
}
