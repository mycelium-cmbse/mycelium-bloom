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
        [TestCase("name", "name")]
        [TestCase(null, null)]
        public void VerifyTheFieldIsReadFromTheMetadata(string field, string expected)
        {
            var metadata = field is null ? null : new Dictionary<string, object> { [ErrorCodes.FieldKey] = field };
            var error = Error.Validation(ErrorCodes.Validation, "Refused.", metadata);

            Assert.That(error.Field, Is.EqualTo(expected));
        }
    }
}
