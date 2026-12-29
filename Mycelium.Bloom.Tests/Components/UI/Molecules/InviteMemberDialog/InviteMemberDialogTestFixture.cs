// ------------------------------------------------------------------------------------------------
// <copyright file="InviteMemberDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.InviteMemberDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.InviteMemberDialog;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;

    using ReactiveUI;

    [TestFixture]
    public sealed class InviteMemberDialogTestFixture
    {
        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(7, false)]
        [TestCase(null, true)]
        public async Task VerifyTheIdentityIsBoundItsErrorShownAtTheFieldAndTheInvitationSent(int? lifetimeDays, bool hasIdentityError)
        {
            using var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var sent = 0;
            var viewModel = new Mock<IInviteMemberDialogViewModel>();
            viewModel.SetupGet(model => model.IsOpen).Returns(true);
            viewModel.SetupGet(model => model.CanClose).Returns(true);
            viewModel.SetupGet(model => model.CanSubmit).Returns(true);
            viewModel.SetupGet(model => model.InvitationLifetimeDays).Returns(lifetimeDays);
            viewModel.SetupGet(model => model.Identity).Returns("a.nowak@example.org");
            viewModel.SetupGet(model => model.Message).Returns(string.Empty);
            viewModel.SetupGet(model => model.IdentityError).Returns(hasIdentityError ? InvitationErrors.IdentityInvalid : null);
            viewModel.SetupGet(model => model.SubmitCommand).Returns(ReactiveCommand.Create(() => { sent++; }));

            this.context.Render<InviteMemberDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var dialog = portalHost.WaitForElement("[role='dialog']");
            var tellsTheLifetime = dialog.TextContent.Contains("expires in 7 days", StringComparison.Ordinal);
            await portalHost.InvokeAsync(() => portalHost.FindComponents<BbInputGroupInput>()[0].Instance.JsOnInput("b.nowak@example.org"));
            var fieldErrors = portalHost.FindComponents<BbFieldError>().Count;
            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Send invitation", StringComparison.Ordinal)).ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tellsTheLifetime, Is.EqualTo(lifetimeDays is not null));
                Assert.That(fieldErrors, Is.EqualTo(hasIdentityError ? 1 : 0));
                Assert.That(sent, Is.EqualTo(1));
                viewModel.VerifySet(model => model.Identity = "b.nowak@example.org", Times.Once());
            }
        }
    }
}
