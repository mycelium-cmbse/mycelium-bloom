// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.FormDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;
    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using ErrorOr;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.UI.Molecules.FormDialog;
    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel;

    using ReactiveUI;

    [TestFixture]
    public sealed class FormDialogTestFixture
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

        [Test]
        public void VerifyTheFocusGoesBackOnceTheDialogCloses()
        {
            var focusManager = new Mock<IFocusManager>();
            BlueprintTestSetup.Configure(this.context);
            this.context.Services.AddSingleton(focusManager.Object);
            var target = new ElementReference("target");

            var component = this.context.Render<FormDialog>(parameters => parameters
                .Add(dialog => dialog.ViewModel, this.viewModel.Object)
                .Add(dialog => dialog.Title, "Rename")
                .Add(dialog => dialog.SubmitText, "Save")
                .Add(dialog => dialog.FocusReturnTarget, target));
            focusManager.Verify(manager => manager.RestoreFocus(It.IsAny<ElementReference?>()), Times.Never);
            this.viewModel.SetupGet(dialog => dialog.IsOpen).Returns(false);
            component.Render();
            component.Render();

            focusManager.Verify(manager => manager.RestoreFocus(target), Times.Once);
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public async Task VerifyTheButtonsFollowTheViewModelAndRunItsCommands(bool busy, bool canSubmit)
        {
            this.viewModel.SetupGet(dialog => dialog.IsBusy).Returns(busy);
            this.viewModel.SetupGet(dialog => dialog.CanClose).Returns(!busy);
            this.viewModel.SetupGet(dialog => dialog.CanSubmit).Returns(canSubmit);
            this.viewModel.SetupGet(dialog => dialog.DialogError).Returns(busy ? Error.Conflict(ErrorCodes.Conflict, "Taken.") : null);
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);

            var component = this.context.Render<FormDialog>(parameters => parameters
                .Add(dialog => dialog.ViewModel, this.viewModel.Object)
                .Add(dialog => dialog.Title, "Rename")
                .Add(dialog => dialog.SubmitText, "Save"));
            await portalHost.WaitForElementAsync("[role='dialog']");
            var cancel = portalHost.FindAll("button").Single(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal));
            var save = portalHost.FindAll("button").Single(button => button.TextContent.Contains("Save", StringComparison.Ordinal));
            var buttons = (cancel.HasAttribute("disabled"), save.HasAttribute("disabled"));

            if (!busy)
            {
                await save.ClickAsync(new MouseEventArgs());
                await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());
            }

            await component.InvokeAsync(() => component.FindComponent<BbDialog>().Instance.OpenChanged.InvokeAsync(false));
            var content = component.FindComponent<BbDialogContent>().Instance;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(buttons, Is.EqualTo((busy, !canSubmit)));
                Assert.That((content.CloseOnEscape, content.CloseOnOverlayClick, content.ShowClose), Is.EqualTo((!busy, !busy, !busy)));
                Assert.That(portalHost.FindAll("[role='alert']"), Has.Count.EqualTo(busy ? 1 : 0));
                Assert.That(this.submitted, Is.EqualTo(busy ? 0 : 1));
                Assert.That(this.closed, Is.EqualTo(busy ? 1 : 2));
            }
        }
    }
}
