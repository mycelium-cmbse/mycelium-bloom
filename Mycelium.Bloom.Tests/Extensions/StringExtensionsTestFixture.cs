// ------------------------------------------------------------------------------------------------
// <copyright file="StringExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public sealed class StringExtensionsTestFixture
    {
        [Test]
        public void VerifyGetCollaboratorColor()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => ((string)null).GetCollaboratorColor(), Throws.ArgumentNullException);
                Assert.That("Orbital Systems".GetCollaboratorColor(), Is.EqualTo(10));
                Assert.That(string.Empty.GetCollaboratorColor(), Is.EqualTo(1));
            }
        }
    }
}
