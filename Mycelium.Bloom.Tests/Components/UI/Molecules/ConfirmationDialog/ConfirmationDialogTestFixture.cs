// ------------------------------------------------------------------------------------------------
// <copyright file="ConfirmationDialogTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.ConfirmationDialog
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using BlazorBlueprint.Components;

    using Bunit;

    using Microsoft.AspNetCore.Components.Web;

    using Mycelium.Bloom.Components.UI.Molecules.ConfirmationDialog;
    using Mycelium.Bloom.Tests.Common;

    using NUnit.Framework;

    [TestFixture]
    public sealed class ConfirmationDialogTestFixture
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

        [TestCase("", "", false, true)]
        [TestCase("Aurora Orbiter", "Aurora", false, false)]
        [TestCase("Aurora Orbiter", "Aurora Orbiter", false, true)]
        [TestCase("Aurora Orbiter", "Aurora Orbiter", true, false)]
        public async Task VerifyConfirmFollowsTheTypedPhraseAndTheRunningAction(string phrase, string typed, bool isConfirming, bool canConfirm)
        {
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var confirmed = 0;
            var closed = 0;

            this.context.Render<ConfirmationDialog>(parameters => parameters
                .Add(component => component.IsOpen, true)
                .Add(component => component.Title, "Delete Aurora Orbiter?")
                .Add(component => component.ConfirmText, "Delete project")
                .Add(component => component.ConfirmationPhrase, phrase)
                .Add(component => component.IsConfirming, isConfirming)
                .Add(component => component.Confirmed, () => confirmed++)
                .Add(component => component.IsOpenChanged, (bool isOpen) => closed += isOpen ? 0 : 1));

            portalHost.WaitForElement("[role='alertdialog']");
            if (phrase.Length > 0)
            {
                await portalHost.InvokeAsync(() => portalHost.FindComponent<BbInputGroupInput>().Instance.JsOnInput(typed));
            }

            var confirm = portalHost.FindAll("button").Single(button => button.TextContent.Contains("Delete project", StringComparison.Ordinal));
            var confirmEnabled = !confirm.HasAttribute("disabled");
            if (confirmEnabled)
            {
                await confirm.ClickAsync(new MouseEventArgs());
            }

            if (!isConfirming)
            {
                await portalHost.FindAll("button").Single(button => button.TextContent.Contains("Cancel", StringComparison.Ordinal)).ClickAsync(new MouseEventArgs());
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmEnabled, Is.EqualTo(canConfirm));
                Assert.That(confirmed, Is.EqualTo(canConfirm ? 1 : 0));
                Assert.That(closed, Is.EqualTo(isConfirming ? 0 : 1));
            }
        }

        [Test]
        public void VerifyAProceedRuleKeepsConfirmDisabled()
        {
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);

            this.context.Render<ConfirmationDialog>(parameters => parameters
                .Add(dialog => dialog.IsOpen, true)
                .Add(dialog => dialog.Title, "Delete Aurora Orbiter?")
                .Add(dialog => dialog.ConfirmText, "Delete project")
                .Add(dialog => dialog.CanProceed, false));

            portalHost.WaitForElement("[role='alertdialog']");

            Assert.That(portalHost.FindAll("button").Single(button => button.TextContent.Contains("Delete project", StringComparison.Ordinal)).HasAttribute("disabled"), Is.True);
        }

        [Test]
        public async Task VerifyClosingIsIgnoredWhileConfirmingAndReopeningClearsThePhrase()
        {
            var portalHost = BlueprintTestSetup.ConfigureWithPortalHost(this.context);
            var closed = 0;

            var component = this.context.Render<ConfirmationDialog>(parameters => parameters
                .Add(dialog => dialog.IsOpen, true)
                .Add(dialog => dialog.Title, "Delete Aurora Orbiter?")
                .Add(dialog => dialog.Description, "This cannot be undone.")
                .Add(dialog => dialog.BodyContent, builder => builder.AddContent(0, "Body"))
                .Add(dialog => dialog.ConfirmText, "Delete project")
                .Add(dialog => dialog.ConfirmationPhrase, "Aurora")
                .Add(dialog => dialog.IsConfirming, true)
                .Add(dialog => dialog.IsOpenChanged, (bool isOpen) => closed += isOpen ? 0 : 1));

            portalHost.WaitForElement("[role='alertdialog']");
            await component.InvokeAsync(() => component.FindComponent<BbAlertDialog>().Instance.OpenChanged.InvokeAsync(false));
            await portalHost.InvokeAsync(() => portalHost.FindComponent<BbInputGroupInput>().Instance.JsOnInput("Aurora"));

            component.Render(parameters => parameters.Add(dialog => dialog.IsConfirming, false).Add(dialog => dialog.IsOpen, false));
            component.Render(parameters => parameters.Add(dialog => dialog.IsOpen, true));

            portalHost.WaitForAssertion(() =>
            {
                var confirm = portalHost.FindAll("button").Single(button => button.TextContent.Contains("Delete project", StringComparison.Ordinal));

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(closed, Is.Zero);
                    Assert.That(confirm.HasAttribute("disabled"), Is.True);
                    Assert.That(portalHost.Markup, Does.Contain("Body"));
                }
            });
        }
    }
}
