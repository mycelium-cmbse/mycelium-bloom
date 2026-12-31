// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationContextViewModelTestFixture.cs" company="Starion Group S.A.">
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

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK.POCO;

    using Organization = Mycelium.SDK.POCO.Organization;

    [TestFixture]
    public sealed class OrganizationContextViewModelTestFixture
    {
        private Mock<IOrganizationContextService> contextService;

        private User account;

        private OrganizationCapabilities capabilities;

        private OrganizationContextViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.account = new User { Id = Guid.NewGuid(), UserName = "Sample Account", Email = "sample@example.org" };
            this.capabilities = new OrganizationCapabilities(false, CanViewMembers: true);
            this.contextService = new Mock<IOrganizationContextService>(MockBehavior.Strict);
            this.contextService.Setup(service => service.GetIsInstallationAdministratorAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
            this.contextService.Setup(service => service.GetAccountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(this.account);
            this.viewModel = new OrganizationContextViewModel(this.contextService.Object, new Mock<ILogger<OrganizationContextViewModel>>().Object);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
        }

        [Test]
        public void VerifyKnownOrganizationIsResolved()
        {
            var organization = this.SetUpOrganization("orbital-systems");
            var isLoadingBeforeTheLocation = this.viewModel.IsLoading;

            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Members);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(isLoadingBeforeTheLocation, Is.True);
                Assert.That(this.viewModel.IsLoading, Is.False);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.Account, Is.EqualTo(this.account));
                Assert.That(this.viewModel.Organization, Is.EqualTo(organization));
                Assert.That(this.viewModel.Capabilities, Is.EqualTo(this.capabilities));
            }
        }

        [Test]
        public void VerifyAccountPageIsResolvedWithoutOrganization()
        {
            this.viewModel.Location = OrganizationLocation.Account;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsLoading, Is.False);
                Assert.That(this.viewModel.Account, Is.EqualTo(this.account));
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.Capabilities, Is.Null);
                this.contextService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public void VerifyLocationOutsideTheAreaIsNotFound()
        {
            this.viewModel.Location = OrganizationLocation.None;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors[0].Type, Is.EqualTo(ErrorType.NotFound));
                this.contextService.VerifyNoOtherCalls();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyErrorOfTheServiceIsExposed(bool isAccountPage)
        {
            var error = Error.Forbidden(ErrorCodes.Forbidden, "Refused.");
            this.contextService.Setup(service => service.GetAccountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(error);
            this.contextService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(error);

            var organizationPage = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Overview);

            this.viewModel.Location = isAccountPage ? OrganizationLocation.Account : organizationPage;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Is.EqualTo(new[] { error }));
                Assert.That(this.viewModel.IsLoading, Is.False);
                Assert.That(this.viewModel.Account, Is.Null);
            }
        }

        [TestCase(OrganizationSection.Settings, true)]
        [TestCase(OrganizationSection.Settings, false)]
        [TestCase(OrganizationSection.Members, true)]
        [TestCase(OrganizationSection.Members, false)]
        public void VerifyPagesAreGatedByTheirCapability(OrganizationSection section, bool granted)
        {
            var pageCapabilities = section == OrganizationSection.Settings ? new OrganizationCapabilities(granted) : new OrganizationCapabilities(false, CanViewMembers: granted);
            this.SetUpOrganization("orbital-systems", pageCapabilities);

            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", section);

            Assert.That(this.viewModel.Errors, Has.Count.EqualTo(granted ? 0 : 1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyInstallationPagesAreOpenOnlyToAnInstallationAdministrator(bool isInstallationAdministrator)
        {
            this.contextService.Setup(service => service.GetIsInstallationAdministratorAsync(It.IsAny<CancellationToken>())).ReturnsAsync(isInstallationAdministrator);

            this.viewModel.Location = OrganizationLocation.ForInstallation(InstallationSection.Organizations);
            var organizationsErrors = this.viewModel.Errors;
            this.viewModel.Location = OrganizationLocation.ForInstallation(InstallationSection.Users);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsLoading, Is.False);
                Assert.That(organizationsErrors, Has.Count.EqualTo(isInstallationAdministrator ? 0 : 1));
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(isInstallationAdministrator ? 0 : 1));
                Assert.That(organizationsErrors.Concat(this.viewModel.Errors).Select(error => error.Type), Has.All.EqualTo(ErrorType.NotFound));
                Assert.That(this.viewModel.IsInstallationAdministrator, Is.EqualTo(isInstallationAdministrator));
                this.contextService.Verify(service => service.GetAccountAsync(It.IsAny<CancellationToken>()), Times.Once);
                this.contextService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public void VerifyInstallationRoleIsReadWithAnOrganization()
        {
            this.SetUpOrganization("orbital-systems");
            this.contextService.Setup(service => service.GetIsInstallationAdministratorAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Overview);

            Assert.That(this.viewModel.IsInstallationAdministrator, Is.True);
        }

        [Test]
        public void VerifyLeavingTheAccountPageForTheInstallationIsRefusedWithoutTheRole()
        {
            this.viewModel.Location = OrganizationLocation.Account;
            var accountErrors = this.viewModel.Errors;

            this.viewModel.Location = OrganizationLocation.ForInstallation(InstallationSection.Users);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(accountErrors, Is.Empty);
                Assert.That(this.viewModel.Errors.Single().Type, Is.EqualTo(ErrorType.NotFound));
                Assert.That(this.viewModel.Account, Is.Null);
            }
        }

        [TestCase(OrganizationLocationKind.Organization, false)]
        [TestCase(OrganizationLocationKind.Organization, true)]
        [TestCase(OrganizationLocationKind.Installation, false)]
        [TestCase(OrganizationLocationKind.Installation, true)]
        public void VerifyUnreadableRoleRefusesTheInstallationPagesOnly(OrganizationLocationKind kind, bool throws)
        {
            this.SetUpOrganization("orbital-systems");
            var role = this.contextService.Setup(service => service.GetIsInstallationAdministratorAsync(It.IsAny<CancellationToken>()));

            if (throws)
            {
                role.ThrowsAsync(new InvalidOperationException("Broken."));
            }
            else
            {
                role.ReturnsAsync(Error.Unexpected(ErrorCodes.Unavailable, "Down."));
            }

            var isInstallation = kind == OrganizationLocationKind.Installation;
            var organizationPage = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Overview);

            this.viewModel.Location = isInstallation ? OrganizationLocation.ForInstallation(InstallationSection.Users) : organizationPage;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(isInstallation ? 1 : 0));
                Assert.That(this.viewModel.Errors.Select(error => error.Type), Has.All.EqualTo(ErrorType.Unexpected));
                Assert.That(this.viewModel.IsInstallationAdministrator, Is.False);
                Assert.That(this.viewModel.Account, isInstallation ? Is.Null : Is.EqualTo(this.account));
            }
        }

        [Test]
        public void VerifyUnexpectedFailureIsExposedAsAnError()
        {
            this.contextService.Setup(service => service.GetAccountAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Broken."));

            this.viewModel.Location = OrganizationLocation.Account;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors[0].Type, Is.EqualTo(ErrorType.Unexpected));
                Assert.That(this.viewModel.Errors[0].Code, Is.EqualTo(ErrorCodes.Unavailable));
            }
        }

        [Test]
        public void VerifyChangingThePageOfTheSameOrganizationDoesNotLoadItAgain()
        {
            this.SetUpOrganization("orbital-systems");
            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Members);
            var loadingStates = new List<bool>();
            this.viewModel.PropertyChanged += (_, _) => loadingStates.Add(this.viewModel.IsLoading);

            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Settings);
            var settingsErrors = this.viewModel.Errors;
            this.viewModel.Location = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Projects);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settingsErrors[0].Type, Is.EqualTo(ErrorType.NotFound));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.Organization, Is.Not.Null);
                Assert.That(loadingStates, Does.Not.Contain(true));
                this.contextService.Verify(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>()), Times.Once);
            }
        }

        [Test]
        public void VerifyLoadingAnotherOrganizationClearsThePreviousOne()
        {
            this.SetUpOrganization("fast");
            var pendingLookup = new TaskCompletionSource<ErrorOr<OrganizationContext>>();
            this.contextService.Setup(service => service.GetOrganizationContextAsync("slow", It.IsAny<CancellationToken>())).Returns(pendingLookup.Task);
            this.viewModel.Location = OrganizationLocation.ForOrganization("fast", OrganizationSection.Overview);

            this.viewModel.Location = OrganizationLocation.ForOrganization("slow", OrganizationSection.Overview);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsLoading, Is.True);
                Assert.That(this.viewModel.Account, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.Capabilities, Is.Null);
                Assert.That(this.viewModel.Errors, Is.Empty);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VerifySlugChangeCancelsThePreviousLookup(bool cancelled)
        {
            var slowLookup = new TaskCompletionSource<ErrorOr<OrganizationContext>>();
            var slowToken = CancellationToken.None;
            this.contextService.Setup(service => service.GetOrganizationContextAsync("slow", It.IsAny<CancellationToken>()))
                .Returns((string _, CancellationToken token) =>
                {
                    slowToken = token;

                    return slowLookup.Task;
                });
            var fast = this.SetUpOrganization("fast");

            this.viewModel.Location = OrganizationLocation.ForOrganization("slow", OrganizationSection.Overview);
            this.viewModel.Location = OrganizationLocation.ForOrganization("fast", OrganizationSection.Overview);

            if (cancelled)
            {
                slowLookup.SetCanceled();
            }
            else
            {
                slowLookup.SetResult(new OrganizationContext(this.account, new Organization { Id = Guid.NewGuid(), Name = "Slow" }, this.capabilities));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(slowToken.IsCancellationRequested, Is.True);
                Assert.That(this.viewModel.IsLoading, Is.False);
                Assert.That(this.viewModel.Organization, Is.EqualTo(fast));
            }
        }

        [Test]
        public void VerifyResetClearsTheContextAndComingBackLoadsItAgain()
        {
            this.SetUpOrganization("orbital-systems");
            var overview = OrganizationLocation.ForOrganization("orbital-systems", OrganizationSection.Overview);
            this.viewModel.Location = OrganizationLocation.None;
            var errorsBeforeTheReset = this.viewModel.Errors;

            this.viewModel.Location = null;
            var isLoadingAfterTheReset = this.viewModel.IsLoading;
            var errorsAfterTheReset = this.viewModel.Errors;
            this.viewModel.Location = overview;
            this.viewModel.Location = null;
            var organizationAfterTheReset = this.viewModel.Organization;
            this.viewModel.Location = overview;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(errorsBeforeTheReset, Has.Count.EqualTo(1));
                Assert.That(isLoadingAfterTheReset, Is.True);
                Assert.That(errorsAfterTheReset, Is.Empty);
                Assert.That(organizationAfterTheReset, Is.Null);
                Assert.That(this.viewModel.Organization.Name, Is.EqualTo("orbital-systems"));
                this.contextService.Verify(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [Test]
        public void VerifyDisposalStopsTheObservation()
        {
            this.SetUpOrganization("first");
            this.viewModel.Location = OrganizationLocation.ForOrganization("first", OrganizationSection.Overview);

            this.viewModel.Dispose();
            this.viewModel.Location = OrganizationLocation.ForOrganization("second", OrganizationSection.Overview);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Organization.Name, Is.EqualTo("first"));
                this.contextService.Verify(service => service.GetOrganizationContextAsync("second", It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        private Organization SetUpOrganization(string slug, OrganizationCapabilities organizationCapabilities = null)
        {
            var organization = new Organization { Id = Guid.NewGuid(), Name = slug };
            var context = new OrganizationContext(this.account, organization, organizationCapabilities ?? this.capabilities);
            this.contextService.Setup(service => service.GetOrganizationContextAsync(slug, It.IsAny<CancellationToken>())).ReturnsAsync(context);

            return organization;
        }
    }
}
