// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceRoutesTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Session
{
    using System;

    using Mycelium.Bloom.Core.Session;

    [TestFixture]
    public sealed class WorkspaceRoutesTestFixture
    {
        private const string ProjectId = "6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01";

        [TestCase(null, "workspace/modeling?project=" + ProjectId)]
        [TestCase(" ", "workspace/modeling?project=" + ProjectId)]
        [TestCase("r&d-lab", "workspace/modeling?project=" + ProjectId + "&organization=r%26d-lab")]
        public void VerifyTheWorkspaceAddressNamesTheProjectAndAnEscapedOrganization(string organizationSlug, string expectedPath)
        {
            Assert.That(WorkspaceRoutes.GetProjectPath(Guid.Parse(ProjectId), organizationSlug), Is.EqualTo(expectedPath));
        }

        [TestCase(null, "/?returnProject=" + ProjectId)]
        [TestCase(" ", "/?returnProject=" + ProjectId)]
        [TestCase("r&d-lab", "/?returnProject=" + ProjectId + "&returnOrganization=r%26d-lab")]
        public void VerifyTheStartPageAddressKeepsTheProjectAndAnEscapedOrganization(string organizationSlug, string expectedPath)
        {
            Assert.That(WorkspaceRoutes.GetConnectionPath(Guid.Parse(ProjectId), organizationSlug), Is.EqualTo(expectedPath));
        }

        [TestCase(ProjectId, "orbital-systems", "workspace/modeling?project=" + ProjectId + "&organization=orbital-systems")]
        [TestCase("not-a-project", "orbital-systems", "account")]
        [TestCase(null, null, "account")]
        public void VerifyTheReturnAddressIsTheWorkspaceOfAProjectOrElseTheHomePage(string returnProject, string returnOrganization, string expectedPath)
        {
            Assert.That(WorkspaceRoutes.GetReturnPath(returnProject, returnOrganization), Is.EqualTo(expectedPath));
        }
    }
}
