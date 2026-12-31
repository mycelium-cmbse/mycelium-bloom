// ------------------------------------------------------------------------------------------------
// <copyright file="SlugExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using Mycelium.Bloom.Extensions;

    [TestFixture]
    public sealed class SlugExtensionsTestFixture
    {
        [Test]
        public void VerifyToSlug()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That("Orbital Systems".ToSlug(64), Is.EqualTo("orbital-systems"));
                Assert.That("  Équipe -- Spatiale 2!  ".ToSlug(64), Is.EqualTo("equipe-spatiale-2"));
                Assert.That("Ørsted Łódź Straße".ToSlug(64), Is.EqualTo("orsted-lodz-strasse"));
                Assert.That("deep-space-lab".ToSlug(64), Is.EqualTo("deep-space-lab"));
                Assert.That("deep-space-lab".ToSlug(5), Is.EqualTo("deep"));
                Assert.That("???".ToSlug(64), Is.Empty);
                Assert.That(((string)null).ToSlug(64), Is.Empty);
            }
        }
    }
}
