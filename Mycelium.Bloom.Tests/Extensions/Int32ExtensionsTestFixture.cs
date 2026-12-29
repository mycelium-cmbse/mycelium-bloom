// ------------------------------------------------------------------------------------------------
// <copyright file="Int32ExtensionsTestFixture.cs" company="Starion Group S.A.">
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
    public sealed class Int32ExtensionsTestFixture
    {
        [Test]
        public void VerifyGetCollaboratorBackgroundStyle()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(1.GetCollaboratorBackgroundStyle(), Is.EqualTo("background: var(--collaborator-c01)"));
                Assert.That(12.GetCollaboratorBackgroundStyle(), Is.EqualTo("background: var(--collaborator-c12)"));
            }
        }
    }
}
