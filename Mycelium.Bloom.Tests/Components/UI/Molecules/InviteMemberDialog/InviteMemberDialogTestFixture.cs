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

    using Bunit;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.InviteMemberDialog;
    using Mycelium.Bloom.Core;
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

        [TestCase(true, false, false)]
        [TestCase(false, true, true)]
        public void VerifyButtonsAndMessagesFollowTheState(bool canSend, bool hasIdentityError, bool hasDialogError)
        {
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var sent = 0;
            var viewModel = new Mock<IInviteMemberDialogViewModel>();
            viewModel.SetupProperty(model => model.IsOpen, true);
            viewModel.SetupGet(model => model.InvitationLifetimeDays).Returns(7);
            viewModel.SetupGet(model => model.Identity).Returns("a.nowak@example.org");
            viewModel.SetupGet(model => model.IdentityError).Returns(hasIdentityError ? InvitationErrors.IdentityInvalid : null);
            viewModel.SetupGet(model => model.Message).Returns(string.Empty);
            viewModel.SetupGet(model => model.DialogError).Returns(hasDialogError ? Error.Unexpected(ErrorCodes.Unavailable, "Failed.") : null);
            viewModel.SetupGet(model => model.CanSend).Returns(canSend);
            viewModel.SetupGet(model => model.SendCommand).Returns(ReactiveCommand.Create(() => { sent++; }));

            this.context.Render<InviteMemberDialog>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var buttons = portalHost.WaitForElement("[role='dialog']").QuerySelectorAll("button");
            var send = buttons.Single(button => button.TextContent.Contains("Send invitation", StringComparison.Ordinal));
            var sendEnabled = !send.HasAttribute("disabled");
            var identityErrors = portalHost.FindAll("#invite-member-identity-error").Count;
            var alerts = portalHost.FindAll("[role=alert]").Count;

            if (sendEnabled)
            {
                send.Click();
            }
            else
            {
                buttons.Single(button => button.TextContent.Trim() == "Cancel").Click();
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sendEnabled, Is.EqualTo(canSend));
                Assert.That(sent, Is.EqualTo(canSend ? 1 : 0));
                Assert.That(viewModel.Object.IsOpen, Is.EqualTo(canSend));
                Assert.That(identityErrors, Is.EqualTo(hasIdentityError ? 1 : 0));
                Assert.That(alerts, Is.EqualTo(hasDialogError ? 1 : 0));
            }
        }
    }
}
