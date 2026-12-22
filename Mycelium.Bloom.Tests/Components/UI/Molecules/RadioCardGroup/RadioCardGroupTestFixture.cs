// ------------------------------------------------------------------------------------------------
// <copyright file="RadioCardGroupTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.RadioCardGroup
{
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.AspNetCore.Components;

    using Mycelium.Bloom.Components.UI.Molecules.RadioCardGroup;
    using Mycelium.Bloom.Tests.Common;

    [TestFixture]
    public sealed class RadioCardGroupTestFixture
    {
        private BunitContext context;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
        }

        private static readonly RadioCardOption<string>[] Options =
        [
            new("regular", "Regular", "No ownership enforcement."),
            new("concurrent", "Concurrent Design", "Strict ownership."),
            new("legacy", "Legacy", "No longer offered.", Disabled: true)
        ];

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(false, "")]
        [TestCase(true, "Choose a project mode.")]
        public void VerifyCardsReportTheChoice(bool groupDisabled, string error)
        {
            BlueprintTestSetup.Configure(this.context);
            var chosen = "regular";

            var cut = this.context.Render<RadioCardGroup<string>>(parameters => parameters
                .Add(component => component.Id, "mode")
                .Add(component => component.Label, "Project mode")
                .Add(component => component.Options, Options)
                .Add(component => component.Value, chosen)
                .Add(component => component.ErrorText, error)
                .Add(component => component.Disabled, groupDisabled)
                .Add(component => component.ValueChanged, EventCallback.Factory.Create<string>(this, value => chosen = value)));

            cut.Find("#mode-option-2").Click();
            var afterDisabledOption = chosen;
            cut.Find("#mode-option-1").Click();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(afterDisabledOption, Is.EqualTo("regular"));
                Assert.That(chosen, Is.EqualTo(groupDisabled ? "regular" : "concurrent"));
                Assert.That(cut.Find("[role=radio][aria-checked=true]").Id, Is.EqualTo(groupDisabled ? "mode-option-0" : "mode-option-1"));
                Assert.That(cut.Find("#mode-option-0").GetAttribute("aria-labelledby"), Is.EqualTo("mode-option-0-title"));
                Assert.That(cut.Find("#mode-option-0").GetAttribute("aria-describedby"), Is.EqualTo("mode-option-0-description"));
                Assert.That(cut.FindAll("[role=radio][disabled]"), Has.Count.EqualTo(groupDisabled ? 3 : 1));
                Assert.That(cut.FindAll("#mode-error"), Has.Count.EqualTo(error.Length > 0 ? 1 : 0));
            }
        }
    }
}
