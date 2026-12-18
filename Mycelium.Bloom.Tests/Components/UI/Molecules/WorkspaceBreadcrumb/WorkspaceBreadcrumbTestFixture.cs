// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceBreadcrumbTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.WorkspaceBreadcrumb
{
    using System;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.WorkspaceBreadcrumb;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Workspace;

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class WorkspaceBreadcrumbTestFixture
    {
        private BunitContext context;

        private Mock<IWorkspaceProjectViewModel> viewModel;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
            this.viewModel = new Mock<IWorkspaceProjectViewModel>();
            this.context.Services.AddSingleton(this.viewModel.Object);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true, 1)]
        [TestCase(false, 0)]
        public void VerifyTheOpenedProjectIsShownWithTheOrganizationItWasOpenedFrom(bool hasOrganization, int organizationLinks)
        {
            this.viewModel.SetupGet(model => model.Project).Returns(new Project { Id = Guid.NewGuid(), Name = "Spacecraft Mission" });
            this.viewModel.SetupGet(model => model.Organization).Returns(hasOrganization ? new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" } : null);
            this.viewModel.SetupGet(model => model.OrganizationPath).Returns(hasOrganization ? "organizations/orbital-systems" : null);

            var breadcrumb = this.context.Render<WorkspaceBreadcrumb>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(breadcrumb.FindAll("a[href='organizations/orbital-systems']"), Has.Count.EqualTo(organizationLinks));
                Assert.That(breadcrumb.Find("[aria-current='page']").TextContent, Does.Contain("Spacecraft Mission"));
            }
        }

        [Test]
        public void VerifyNothingIsShownWithoutAnOpenedProject()
        {
            var breadcrumb = this.context.Render<WorkspaceBreadcrumb>();

            Assert.That(breadcrumb.Markup.Trim(), Is.Empty);
        }
    }
}
