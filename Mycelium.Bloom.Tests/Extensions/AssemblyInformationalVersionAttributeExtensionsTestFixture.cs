// ------------------------------------------------------------------------------------------------
// <copyright file="AssemblyInformationalVersionAttributeExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using System.Reflection;

    using Mycelium.Bloom.Extensions;

    [TestFixture]
    public sealed class AssemblyInformationalVersionAttributeExtensionsTestFixture
    {
        [TestCase("0.1.1+5a95e916c4d2", "0.1.1")]
        [TestCase("1.0.0-rc.1+5a95e916", "1.0.0-rc.1")]
        [TestCase("0.1.1", "0.1.1")]
        public void VerifyTheProductVersionDropsTheBuildMetadata(string informationalVersion, string expected)
        {
            Assert.That(new AssemblyInformationalVersionAttribute(informationalVersion).ProductVersion, Is.EqualTo(expected));
        }
    }
}
