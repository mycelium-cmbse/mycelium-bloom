// ------------------------------------------------------------------------------------------------
// <copyright file="PendingInvitationsListTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.PendingInvitationsList
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;
    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Web;

    using Moq;

    using Mycelium.Bloom.Components.UI.Organisms.PendingInvitationsList;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Organization;
    using Mycelium.SDK;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    [TestFixture]
    public sealed class PendingInvitationsListTestFixture
    {
        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            BlueprintTestSetup.Configure(this.context);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true, false, 0, 1, 0, 0, 0)]
        [TestCase(true, true, 0, 0, 0, 1, 0)]
        [TestCase(false, true, 0, 0, 0, 1, 0)]
        [TestCase(false, false, 2, 0, 2, 0, 0)]
        [TestCase(false, false, 0, 0, 0, 0, 1)]
        public void VerifyTheListFlipsOnBusyErrorsAndRows(bool isBusy, bool failed, int rowCount, int skeletons, int rows, int alerts, int empties)
        {
            var now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            var invitation = new InvitationSummary(Guid.NewGuid(), "a.nowak@example.org", OrganizationMembershipRole.Member, new User { Id = Guid.NewGuid(), UserName = "Jean Dupont", Email = "j.dupont@example.org" }, now.UtcDateTime, now.UtcDateTime.AddDays(5));
            var viewModel = new Mock<IPendingInvitationsViewModel>();
            viewModel.SetupGet(model => model.IsBusy).Returns(isBusy);
            viewModel.SetupGet(model => model.Errors).Returns(failed ? [Error.NotFound(ErrorCodes.NotFound, "The organization does not exist.")] : []);
            viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<InvitationRowViewModel>(new ObservableCollection<InvitationRowViewModel>(Enumerable.Range(0, rowCount).Select(_ => new InvitationRowViewModel(invitation, now)))));
            viewModel.SetupGet(model => model.ResendErrors).Returns(new Dictionary<Guid, Error>());
            viewModel.SetupGet(model => model.CancelErrors).Returns([]);

            var cut = this.context.Render<PendingInvitationsList>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cut.FindAll("[role=status]"), Has.Count.EqualTo(skeletons));
                Assert.That(cut.FindComponents<BbItem>(), Has.Count.EqualTo(rows));
                Assert.That(cut.FindAll("[role=alert]").Select(alert => alert.TextContent.Trim()), Is.EqualTo(Enumerable.Repeat("The organization does not exist.", alerts)));
                Assert.That(cut.FindComponents<BbEmpty>(), Has.Count.EqualTo(empties));
            }
        }

        [Test]
        public void VerifyTheRowActionsRunTheirCommandsAndTheRefusalShowsOnTheRow()
        {
            var now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            var invitation = new InvitationSummary(Guid.NewGuid(), "a.nowak@example.org", OrganizationMembershipRole.Member, new User { Id = Guid.NewGuid(), UserName = "Jean Dupont", Email = "j.dupont@example.org" }, now.UtcDateTime, now.UtcDateTime.AddDays(5));
            var row = new InvitationRowViewModel(invitation, now);
            var resent = new List<InvitationRowViewModel>();
            var asked = new List<InvitationRowViewModel>();
            var viewModel = new Mock<IPendingInvitationsViewModel>();
            viewModel.SetupGet(model => model.IsBusy).Returns(false);
            viewModel.SetupGet(model => model.Errors).Returns([]);
            viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<InvitationRowViewModel>(new ObservableCollection<InvitationRowViewModel>([row])));
            viewModel.SetupGet(model => model.ResendErrors).Returns(new Dictionary<Guid, Error> { [invitation.Id] = Error.Unexpected(ErrorCodes.Unavailable, "Down.") });
            viewModel.SetupGet(model => model.CancelErrors).Returns([]);
            viewModel.SetupGet(model => model.ResendCommand).Returns(ReactiveCommand.Create<InvitationRowViewModel>(resent.Add));
            viewModel.SetupGet(model => model.AskCancelCommand).Returns(ReactiveCommand.Create<InvitationRowViewModel>(asked.Add));
            viewModel.SetupGet(model => model.CanAct).Returns(true);

            var cut = this.context.Render<PendingInvitationsList>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            var buttons = cut.FindAll("button");
            buttons.Single(button => button.GetAttribute("aria-label") == "Resend the invitation of a.nowak@example.org").Click();
            buttons.Single(button => button.GetAttribute("aria-label") == "Cancel the invitation of a.nowak@example.org").Click();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(resent, Is.EqualTo(new[] { row }));
                Assert.That(asked, Is.EqualTo(new[] { row }));
                Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyTheConfirmationRunsTheCancelOrIsDismissed()
        {
            var portalHost = this.context.Render<BbPortalHost>();
            var now = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
            var invitation = new InvitationSummary(Guid.NewGuid(), "a.nowak@example.org", OrganizationMembershipRole.Member, new User { Id = Guid.NewGuid(), UserName = "Jean Dupont", Email = "j.dupont@example.org" }, now.UtcDateTime, now.UtcDateTime.AddDays(5));
            var row = new InvitationRowViewModel(invitation, now);
            var confirmed = 0;
            var viewModel = new Mock<IPendingInvitationsViewModel>();
            viewModel.SetupGet(model => model.Errors).Returns([]);
            viewModel.SetupGet(model => model.Rows).Returns(new ReadOnlyObservableCollection<InvitationRowViewModel>(new ObservableCollection<InvitationRowViewModel>([row])));
            viewModel.SetupGet(model => model.ResendErrors).Returns(new Dictionary<Guid, Error>());
            viewModel.SetupGet(model => model.CancelErrors).Returns([]);
            viewModel.SetupGet(model => model.CanAct).Returns(true);
            viewModel.SetupGet(model => model.InvitationToCancel).Returns(row);
            viewModel.SetupGet(model => model.ConfirmCancelCommand).Returns(ReactiveCommand.Create(() => { confirmed++; }));

            this.context.Render<PendingInvitationsList>(parameters => parameters.Add(component => component.ViewModel, viewModel.Object));
            portalHost.WaitForElement("[role='alertdialog']");
            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Cancel invitation", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());
            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Keep", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmed, Is.EqualTo(1));
                viewModel.VerifySet(model => model.InvitationToCancel = null, Times.Once);
            }
        }
    }
}
