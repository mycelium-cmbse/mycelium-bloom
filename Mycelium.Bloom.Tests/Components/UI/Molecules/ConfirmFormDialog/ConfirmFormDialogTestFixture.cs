// ------------------------------------------------------------------------------------------------
// <copyright file="ConfirmFormDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.ConfirmFormDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;
    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Web;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.ConfirmFormDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel;

    using ReactiveUI;

    [TestFixture]
    public sealed class ConfirmFormDialogTestFixture
    {
        private BunitContext context;

        private Mock<IFormDialogViewModel> viewModel;

        private int submitted;

        private int closed;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.submitted = 0;
            this.closed = 0;
            this.viewModel = new Mock<IFormDialogViewModel>();
            this.viewModel.SetupGet(dialog => dialog.IsOpen).Returns(true);
            this.viewModel.SetupGet(dialog => dialog.SubmitCommand).Returns(ReactiveCommand.Create(() => { this.submitted++; }));
            this.viewModel.SetupGet(dialog => dialog.CloseCommand).Returns(ReactiveCommand.Create(() => { this.closed++; }));
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyConfirmRunsTheSubmitOnlyWhenAllowedAndCancelRunsTheClose(bool canSubmit)
        {
            this.viewModel.SetupGet(dialog => dialog.CanSubmit).Returns(canSubmit);
            this.viewModel.SetupGet(dialog => dialog.DialogError).Returns(canSubmit ? null : Error.Forbidden(ErrorCodes.Forbidden, "Refused."));
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);

            this.context.Render<ConfirmFormDialog>(parameters => parameters
                .Add(dialog => dialog.ViewModel, this.viewModel.Object)
                .Add(dialog => dialog.Title, "Archive Aurora?")
                .Add(dialog => dialog.ConfirmText, "Archive"));
            await portalHost.WaitForElementAsync("[role='dialog']");
            var confirm = portalHost.FindAll("button").Single(button => button.TextContent.Contains("Archive", StringComparison.Ordinal));
            var confirmDisabled = confirm.HasAttribute("disabled");

            if (canSubmit)
            {
                await confirm.ClickAsync(new MouseEventArgs());
            }

            await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmDisabled, Is.EqualTo(!canSubmit));
                Assert.That(portalHost.FindAll("[role='alert']"), Has.Count.EqualTo(canSubmit ? 0 : 1));
                Assert.That(this.submitted, Is.EqualTo(canSubmit ? 1 : 0));
                Assert.That(this.closed, Is.EqualTo(1));
            }
        }
    }
}
