// ------------------------------------------------------------------------------------------------
// <copyright file="AccountOrganizationsViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Organization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class AccountOrganizationsViewModelTestFixture
    {
        private Mock<IAccountOrganizationService> service;

        private Mock<ILogger<AccountOrganizationsViewModel>> logger;

        private SynchronizationContext testContext;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.service = new Mock<IAccountOrganizationService>(MockBehavior.Strict);
            this.logger = new Mock<ILogger<AccountOrganizationsViewModel>>();
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        [Test]
        public void VerifyTheCardsCountTheListsOfTheOrganization()
        {
            var payload = new Organization { Id = Guid.NewGuid(), Name = "Payload Lab" };
            var orbital = new Organization { Id = Guid.NewGuid(), Name = "Orbital Systems" };
            orbital.Projects.Add(new FunctionalProject { Id = Guid.NewGuid(), Name = "Aurora" });
            orbital.InvolvedUser.Add(new OrganizationMember { Id = Guid.NewGuid(), Role = OrganizationMembershipRole.Owner, User = new User { Id = Guid.NewGuid() } });
            orbital.InvolvedUser.Add(new OrganizationMember { Id = Guid.NewGuid(), Role = OrganizationMembershipRole.Member, User = new User { Id = Guid.NewGuid() } });
            orbital.InvolvedUser.Add(new OrganizationMember { Id = Guid.NewGuid(), Role = OrganizationMembershipRole.Member, User = new User { Id = Guid.NewGuid(), Status = ActivationStatus.Deleted } });
            IReadOnlyList<AccountOrganization> organizations = [new(payload, "payload-lab", OrganizationMembershipRole.Member), new(orbital, "orbital-systems", OrganizationMembershipRole.Administrator)];
            this.service.Setup(service => service.GetAccountOrganizationsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(ErrorOrFactory.From(organizations));

            using var viewModel = new AccountOrganizationsViewModel(this.service.Object, this.logger.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Organizations.Items, Has.Count.EqualTo(2));
                Assert.That(viewModel.Rows[1].ProjectsText, Is.EqualTo("1 project"));
                Assert.That(viewModel.Rows[1].MembersText, Is.EqualTo("2 members"));
                Assert.That(viewModel.Rows[1].Initial, Is.EqualTo("O"));
                Assert.That(viewModel.Rows[1].TileColor, Is.EqualTo(10));
                Assert.That(viewModel.Rows[1].Href, Is.EqualTo("organizations/orbital-systems"));
                Assert.That((viewModel.Rows[1].IsAdministrator, viewModel.Rows[1].RoleLabel), Is.EqualTo((true, "Organization Administrator")));
                Assert.That((viewModel.Rows[0].IsAdministrator, viewModel.Rows[0].RoleLabel), Is.EqualTo((false, "Organization Member")));
            }
        }

        [Test]
        public void VerifyTheViewModelIsBusyUntilTheServiceAnswersAndAnUnknownRoleDoesNotAdminister()
        {
            var answer = new TaskCompletionSource<ErrorOr<IReadOnlyList<AccountOrganization>>>();
            this.service.Setup(service => service.GetAccountOrganizationsAsync(It.IsAny<CancellationToken>())).Returns(answer.Task);

            using var viewModel = new AccountOrganizationsViewModel(this.service.Object, this.logger.Object);
            var busy = (viewModel.IsBusy, viewModel.Rows.Count);
            answer.SetResult(ErrorOrFactory.From<IReadOnlyList<AccountOrganization>>([new AccountOrganization(new Organization { Name = null }, "nameless", OrganizationMembershipRole.Owner), new AccountOrganization(new Organization { Name = "  orbital" }, "orbital", (OrganizationMembershipRole)99)]));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(busy, Is.EqualTo((true, 0)));
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That((viewModel.Rows[0].Initial, viewModel.Rows[0].IsAdministrator), Is.EqualTo((string.Empty, true)));
                Assert.That((viewModel.Rows[1].Initial, viewModel.Rows[1].IsAdministrator), Is.EqualTo(("O", false)));
            }
        }

        [Test]
        public void VerifyAFailedLoadKeepsTheErrorsOfTheService()
        {
            this.service.Setup(service => service.GetAccountOrganizationsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Error.Unexpected("Bloom.Unavailable", "Down"));

            using var viewModel = new AccountOrganizationsViewModel(this.service.Object, this.logger.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Rows, Is.Empty);
                Assert.That(viewModel.Errors.Single().Description, Is.EqualTo("Down"));
            }
        }
    }
}
