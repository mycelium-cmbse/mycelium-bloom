// ------------------------------------------------------------------------------------------------
// <copyright file="RowActionMenuTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Molecules.RowActionMenu
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using Bunit;

    using Mycelium.Bloom.Components.UI.Molecules.RowActionMenu;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel;

    using ReactiveUI;

    using ActionMenuComponent = Mycelium.Bloom.Components.UI.Molecules.ActionMenu.ActionMenu;

    [TestFixture]
    public sealed class RowActionMenuTestFixture
    {
        private static readonly string[] AuroraOnly = ["Aurora"];

        private static readonly (string, bool, bool)[] ExpectedItems = [("Archive", false, false), ("Delete", true, true)];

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

        [Test]
        public async Task VerifyEntriesMapToTheMenuAndTheChosenOneRunsOnTheRow()
        {
            var archived = new List<string>();
            var deleted = new List<string>();
            RowAction<string>[] actions =
            [
                new("Archive", true, false, ReactiveCommand.Create<string>(archived.Add)),
                new("Delete", false, true, ReactiveCommand.Create<string>(deleted.Add))
            ];

            var component = this.context.Render<RowActionMenu<string>>(parameters => parameters
                .Add(menu => menu.Row, "Aurora")
                .Add(menu => menu.Actions, actions)
                .Add(menu => menu.TriggerAriaLabel, "Actions for Aurora"));
            var menu = component.FindComponent<ActionMenuComponent>().Instance;
            await component.InvokeAsync(() => menu.ItemSelected.InvokeAsync(menu.Items[0]));
            await component.InvokeAsync(() => menu.ItemSelected.InvokeAsync(menu.Items[1]));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(menu.Items.Select(item => (item.Label, item.Disabled, item.Destructive)), Is.EqualTo(ExpectedItems));
                Assert.That(component.Find("button").GetAttribute("aria-label"), Is.EqualTo("Actions for Aurora"));
                Assert.That(archived, Is.EqualTo(AuroraOnly));
                Assert.That(deleted, Is.Empty);
            }
        }
    }
}
