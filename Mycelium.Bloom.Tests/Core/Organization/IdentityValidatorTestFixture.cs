// ------------------------------------------------------------------------------------------------
// <copyright file="IdentityValidatorTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Organization
{
    using Mycelium.Bloom.Core.Organization;

    using NUnit.Framework;

    [TestFixture]
    public sealed class IdentityValidatorTestFixture
    {
        [TestCase("new.person@example.org", true)]
        [TestCase("l.moreau", true)]
        [TestCase("ab", true)]
        [TestCase("a", false)]
        [TestCase("a@b", false)]
        [TestCase("a@b@example.org", false)]
        [TestCase("new person@example.org", false)]
        [TestCase("l moreau", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void VerifyOnlyAnEmailAddressOrAUsernameIsAccepted(string text, bool expected)
        {
            Assert.That(IdentityValidator.IsEmailOrUsername(text), Is.EqualTo(expected));
        }
    }
}
