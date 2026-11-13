// ------------------------------------------------------------------------------------------------
// <copyright file="ServerAddressExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using System;

    using Mycelium.Bloom.Extensions;

    [TestFixture]
    public sealed class ServerAddressExtensionsTestFixture
    {
        [TestCase("https://mycelium-fabric.apps.ocp4.innershift.sodigital.io/", "aHR0cHM6Ly9teWNlbGl1bS1mYWJyaWMuYXBwcy5vY3A0LmlubmVyc2hpZnQuc29kaWdpdGFsLmlvLw")]
        [TestCase("http://localhost:5000/api", "aHR0cDovL2xvY2FsaG9zdDo1MDAwL2FwaQ")]
        public void VerifyAServerAddressMakesOneRouteSegmentThatReadsBackTheSameAddress(string address, string expectedSegment)
        {
            var segment = new Uri(address).ServerSegment;
            var isRead = Uri.TryReadServerSegment(segment, out var readAddress);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(segment, Is.EqualTo(expectedSegment));
                Assert.That(isRead, Is.True);
                Assert.That(readAddress, Is.EqualTo(new Uri(address)));
            }
        }

        [TestCase(null)]
        [TestCase("account")]
        [TestCase("aHR0+bad")]
        [TestCase("aHR0cP8")]
        [TestCase("aHR0cA")]
        [TestCase("aHR0cHM6Ly91c2VyOnNlY3JldEBmYWJyaWMuZXhhbXBsZS5vcmcv")]
        public void VerifyASegmentThatDoesNotCarryAPlainHttpAddressIsRefused(string segment)
        {
            var isRead = Uri.TryReadServerSegment(segment, out var address);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isRead, Is.False);
                Assert.That(address, Is.Null);
            }
        }
    }
}
