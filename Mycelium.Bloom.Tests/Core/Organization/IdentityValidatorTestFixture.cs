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
        [TestCase("new.person@example.org", true, true)]
        [TestCase("l.moreau", false, true)]
        [TestCase("ab", false, true)]
        [TestCase("a", false, false)]
        [TestCase("a@b", false, false)]
        [TestCase("a@b@example.org", false, false)]
        [TestCase("new person@example.org", false, false)]
        [TestCase("l moreau", false, false)]
        [TestCase("", false, false)]
        [TestCase(null, false, false)]
        public void VerifyAnEmailAddressAndAUsernameAreToldApart(string text, bool isEmail, bool isEmailOrUsername)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(IdentityValidator.IsEmail(text), Is.EqualTo(isEmail));
                Assert.That(IdentityValidator.IsEmailOrUsername(text), Is.EqualTo(isEmailOrUsername));
            }
        }
    }
}
