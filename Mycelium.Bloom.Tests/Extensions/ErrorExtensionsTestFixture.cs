// ------------------------------------------------------------------------------------------------
// <copyright file="ErrorExtensionsTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Extensions
{
    using System.Collections.Generic;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Extensions;

    [TestFixture]
    public sealed class ErrorExtensionsTestFixture
    {
        [Test]
        public void VerifyField()
        {
            var named = Error.Validation(ErrorCodes.Validation, "Refused.", new Dictionary<string, object> { [ErrorCodes.FieldKey] = "name" });
            var unnamed = Error.Validation(ErrorCodes.Validation, "Refused.");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(named.Field, Is.EqualTo("name"));
                Assert.That(unnamed.Field, Is.Null);
            }
        }
    }
}
