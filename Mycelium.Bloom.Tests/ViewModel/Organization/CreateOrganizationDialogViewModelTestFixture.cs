// ------------------------------------------------------------------------------------------------
// <copyright file="CreateOrganizationDialogViewModelTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class CreateOrganizationDialogViewModelTestFixture
    {
        private Mock<IAccountOrganizationService> service;

        private CreateOrganizationDialogViewModel viewModel;

        [SetUp]
        public async Task SetUp()
        {
            this.service = new Mock<IAccountOrganizationService>(MockBehavior.Strict);
            this.viewModel = new CreateOrganizationDialogViewModel(this.service.Object, Mock.Of<ILogger<CreateOrganizationDialogViewModel>>());
            await this.viewModel.OpenCommand.Execute().ToTask();
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [Test]
        public void VerifyTheSlugFollowsTheNameUntilItIsTypedAndAgainOnceEmptied()
        {
            this.viewModel.Name = "Deep Space";
            this.viewModel.Name = "Deep Space Lab";
            var proposed = this.viewModel.Slug;
            this.viewModel.Slug = "dsl";
            this.viewModel.Name = "Deep Space Laboratory";
            var typed = this.viewModel.Slug;
            this.viewModel.Slug = null;
            this.viewModel.Name = "Deep Space Lab";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(proposed, Is.EqualTo("deep-space-lab"));
                Assert.That(typed, Is.EqualTo("dsl"));
                Assert.That(this.viewModel.Slug, Is.EqualTo("deep-space-lab"));
            }
        }

        [TestCase("Deep Space Lab", "dsl", 1, false, true)]
        [TestCase(" ", "dsl", 1, false, false)]
        [TestCase("Deep Space Lab", "", 1, false, false)]
        [TestCase("Deep Space Lab", "Deep Space", 1, true, false)]
        [TestCase("Deep Space Lab", "dsl-", 1, false, true)]
        [TestCase("Deep Space Lab", "dsl--", 1, true, false)]
        [TestCase("Deep Space Lab", "-", 1, false, false)]
        [TestCase("Deep Space Lab", "a", 64, false, true)]
        [TestCase("Deep Space Lab", "a", 65, true, false)]
        public void VerifyTheFormIsChecked(string name, string slug, int repeat, bool hasSlugError, bool canSubmit)
        {
            this.viewModel.Name = name;
            this.viewModel.Slug = string.Concat(Enumerable.Repeat(slug, repeat));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.SlugError, Is.EqualTo(hasSlugError ? OrganizationErrors.SlugInvalid : null));
                Assert.That(this.viewModel.CanSubmit, Is.EqualTo(canSubmit));
            }
        }

        [Test]
        public async Task VerifyTheOrganizationIsCreatedPublishedAndTheNextOpeningIsEmpty()
        {
            var created = new AccountOrganization(new Organization { Id = Guid.NewGuid(), Name = "Deep Space Lab" }, "deep-space-lab", OrganizationMembershipRole.Administrator);
            var request = new CreateOrganizationRequest("Deep Space Lab", "deep-space-lab", "Mission studies");
            this.service.Setup(service => service.CreateOrganizationAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(created);
            var published = new List<AccountOrganization>();
            using var subscription = this.viewModel.Results.Subscribe(published.Add);

            this.viewModel.Name = " Deep Space Lab ";
            this.viewModel.Slug = "deep-space-lab-";
            this.viewModel.Description = "Mission studies ";
            await this.viewModel.SubmitCommand.Execute().ToTask();
            var isOpen = this.viewModel.IsOpen;
            await this.viewModel.OpenCommand.Execute().ToTask();
            var reopened = (this.viewModel.Name, this.viewModel.Slug, this.viewModel.Description);
            this.viewModel.Name = new string('a', 70);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isOpen, Is.False);
                Assert.That(published, Is.EqualTo(new[] { created }));
                Assert.That(reopened, Is.EqualTo((string.Empty, string.Empty, string.Empty)));
                Assert.That((this.viewModel.Slug.Length, this.viewModel.SlugError), Is.EqualTo((OrganizationRoutes.MaxSlugLength, (ErrorOr.Error?)null)));
            }
        }

        [Test]
        public async Task VerifyATakenSlugIsRefusedOnTheFieldUntilItChanges()
        {
            this.service.Setup(service => service.CreateOrganizationAsync(It.IsAny<CreateOrganizationRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(OrganizationErrors.SlugTaken);

            this.viewModel.Name = "Orbital Systems";
            await this.viewModel.SubmitCommand.Execute().ToTask();
            var refusal = (this.viewModel.SlugError, this.viewModel.DialogError, this.viewModel.IsOpen, this.viewModel.Name);
            this.viewModel.Slug = "orbital-systems-2";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(refusal, Is.EqualTo(((ErrorOr.Error?)OrganizationErrors.SlugTaken, (ErrorOr.Error?)null, true, "Orbital Systems")));
                Assert.That(this.viewModel.SlugError, Is.Null);
            }
        }
    }
}
