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
        [TestCase(1, "background: var(--collaborator-c01)")]
        [TestCase(12, "background: var(--collaborator-c12)")]
        public void VerifyGetCollaboratorBackgroundStyle(int collaboratorColor, string expectedStyle)
        {
            Assert.That(collaboratorColor.GetCollaboratorBackgroundStyle(), Is.EqualTo(expectedStyle));
        }
    }
}
