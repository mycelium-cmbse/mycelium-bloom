// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectServiceTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Context
{
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.Extensions.DependencyInjection;

    using Mycelium.Bloom.Core.Context;

    /// <summary>
    /// Tests that the open project is read from the workspace address as it is at the time of the read.
    /// </summary>
    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class WorkspaceProjectServiceTestFixture : BunitContext
    {
        /// <summary>
        /// Disposes the bUnit context after each test.
        /// </summary>
        [TearDown]
        public Task TearDown()
        {
            return this.DisposeAsync().AsTask();
        }

        [Test]
        public void VerifyTheProjectFollowsTheWorkspaceAddress()
        {
            var navigation = this.Services.GetRequiredService<NavigationManager>();
            var workspaceProject = new WorkspaceProjectService(navigation);

            navigation.NavigateTo("/workspace/modeling");
            var withoutProject = workspaceProject.ProjectId;
            navigation.NavigateTo("/workspace/modeling?project=kestrel-1&selectedElement=aocs");
            var withProject = workspaceProject.ProjectId;
            navigation.NavigateTo("/workspace/modeling?project=%20");
            var withBlankProject = workspaceProject.ProjectId;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(withoutProject, Is.Null);
                Assert.That(withProject, Is.EqualTo("kestrel-1"));
                Assert.That(withBlankProject, Is.Null);
            }
        }

        [Test]
        public void VerifyANullNavigationServiceIsRejected()
        {
            Assert.That(() => new WorkspaceProjectService(null), Throws.ArgumentNullException);
        }
    }
}
