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
        [TestCase("Orbital Systems", 10, "background: var(--collaborator-c10)")]
        [TestCase("", 1, "background: var(--collaborator-c01)")]
        public void VerifyATextAlwaysGivesTheSameCollaboratorColour(string text, int expectedColor, string expectedStyle)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(text.GetCollaboratorColor(), Is.EqualTo(expectedColor));
                Assert.That(text.GetCollaboratorColor().GetCollaboratorBackgroundStyle(), Is.EqualTo(expectedStyle));
            }
        }
    }
}
