// ------------------------------------------------------------------------------------------------
// <copyright file="ServerPathBaseTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Hosting
{
    using System;
    using System.Net;
    using System.Threading.Tasks;

    using AngleSharp.Html.Parser;

    using Microsoft.AspNetCore.Mvc.Testing;

    using Mycelium.Bloom.Components;

    [TestFixture]
    public sealed class ServerPathBaseTestFixture
    {
        private WebApplicationFactory<App> application;

        [SetUp]
        public void SetUp()
        {
            this.application = new WebApplicationFactory<App>();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.application.DisposeAsync();
        }

        [TestCase("/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/account", HttpStatusCode.OK, "/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/")]
        [TestCase("/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv", HttpStatusCode.OK, "/aHR0cHM6Ly9mYWJyaWMuZXhhbXBsZS5vcmcv/")]
        [TestCase("/", HttpStatusCode.OK, "/")]
        [TestCase("/aGVsbG8/account", HttpStatusCode.NotFound, "/")]
        public async Task VerifyAFirstSegmentThatNamesAServerBecomesTheBaseAddress(string path, HttpStatusCode expectedStatus, string expectedBase)
        {
            using var client = this.application.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

            using var response = await client.GetAsync(path);
            using var document = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
                Assert.That(document.QuerySelector("base")?.GetAttribute("href"), Is.EqualTo(expectedBase));
            }
        }
    }
}
