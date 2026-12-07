// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramCompartmentProjectionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.Diagram
{
    using System;
    using System.Collections.Immutable;
    using System.Linq;
    using System.Threading.Tasks;

    using Blazor.Diagrams.Core.Geometry;

    using Bunit;

    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;

    using Mycelium.Bloom.Components.UI.Organisms.Diagram;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;

    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.Parts;

    [TestFixture]
    public sealed class DiagramCompartmentProjectionTestFixture
    {
        private readonly DiagramTestServices diagrams = new();

        private BunitContext context;

        private ContextAwareService selection;

        private DiagramViewModel owner;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.context.Services.AddApplicationServices();
            this.context.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));
            this.context.JSInterop.Mode = JSRuntimeMode.Loose;
            this.context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            this.context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 1000, 700));
            this.selection = new ContextAwareService();
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
            this.owner?.Dispose();
            this.selection.Dispose();
            this.diagrams.Dispose();
        }

        [TestCase("reduce")]
        [TestCase("add")]
        [TestCase("replace")]
        [TestCase("reorder")]
        [TestCase("compartments")]
        [TestCase("add-compartment")]
        public async Task VerifyUpdateProjectionRendersCoherentRowBindings(string change)
        {
            var first = new AttributeUsage { Id = Guid.NewGuid(), ElementId = "first", DeclaredName = "first" };
            var second = new AttributeUsage { Id = Guid.NewGuid(), ElementId = "second", DeclaredName = "second" };
            var third = new AttributeUsage { Id = Guid.NewGuid(), ElementId = "third", DeclaredName = "third" };
            var shell = DiagramTestFactory.Node(new PartUsage { ElementId = "parent" }) with
            {
                Compartments = [new("attributes", [new("first = 1", first), new("second = 2", second), new("plain text")]), new("notes", [new("note")])]
            };
            this.owner = this.diagrams.CreateViewModel(new DiagramProjection([shell], []), this.selection);
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, this.owner));
            var node = this.owner.GetNodeViewModel(shell.Occurrence.Id);
            var retained = node.Compartments[0].Rows[0].Selection;
            var replaced = node.Compartments[0].Rows[1].Selection;
            await component.Find("[data-element-id='first']").ClickAsync(new MouseEventArgs { Detail = 0 });
            Assert.That(this.selection.SelectedElement, Is.SameAs(first));
            ImmutableArray<DiagramCompartmentRowPresentation> rows = change switch
            {
                "reduce" => [new("first reduced", first)],
                "add" => [new("first added", first), new("second = 2", second), new("third = 3", third), new("plain text")],
                "replace" => [new("first replaced", first), new("replacement", new AttributeUsage { Id = second.Id, ElementId = second.ElementId })],
                "reorder" => [new("second = 2", second), new("plain text"), new("first reordered", first)],
                _ => [new("first relocated", first), new("second = 2", second), new("plain text")]
            };
            var attributes = new DiagramCompartmentPresentation("updated attributes", rows, true);
            var replacement = shell with
            {
                Compartments = change switch
                {
                    "compartments" => [shell.Compartments[1], attributes],
                    "add-compartment" => [attributes, shell.Compartments[1], new("constraints", [new("new plain compartment")])],
                    _ => [attributes, shell.Compartments[1]]
                }
            };

            await component.InvokeAsync(() => this.owner.UpdateProjection(new DiagramProjection([replacement], [])));

            await component.WaitForAssertionAsync(() =>
            {
                var rendered = component.Find("[aria-label='updated attributes']");
                var selectedRow = node.Compartments.SelectMany(compartment => compartment.Rows).Single(row => ReferenceEquals(row.Selection, retained));

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(rendered.QuerySelectorAll(".diagram-row"), Has.Length.EqualTo(rows.Length));
                    Assert.That(rendered.TextContent, Does.Contain(rows.Single(row => ReferenceEquals(row.Element, first)).Text));
                    Assert.That(rendered.QuerySelector("[aria-label='More members']"), Is.Not.Null);
                    Assert.That(selectedRow.Selection, Is.SameAs(retained));
                    Assert.That(retained.IsSelected, Is.True);
                    Assert.That(retained.Element, Is.SameAs(first));
                    Assert.That(component.FindAll("button button, button a, button input, button [tabindex]"), Is.Empty);
                    Assert.That(component.FindAll(".diagram-compartment"), Has.Count.EqualTo(change == "add-compartment" ? 3 : 2));
                }
            });

            if (change is "reduce" or "replace")
            {
                replaced.Select();

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(replaced.IsSelected, Is.False);
                    Assert.That(this.selection.SelectedElement, Is.SameAs(first));
                    Assert.That(node.Compartments.SelectMany(compartment => compartment.Rows).Select(row => row.Selection), Has.None.SameAs(replaced));
                }
            }

            if (change == "replace")
            {
                var replacementRow = node.Compartments[0].Rows[1];

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(replacementRow.Selection, Is.Not.SameAs(replaced));
                    Assert.That(replacementRow.Selection.Element, Is.SameAs(replacementRow.Presentation.Element));
                    Assert.That(replacementRow.Selection.Element, Is.Not.SameAs(second));
                }

                await component.Find("[data-element-id='second']").ClickAsync(new MouseEventArgs { Detail = 0 });

                Assert.That(this.selection.SelectedElement, Is.SameAs(replacementRow.Presentation.Element));
            }

            await component.InvokeAsync(() => this.owner.UpdateProjection(new DiagramProjection([replacement with { Compartments = [] }], [])));

            await component.WaitForAssertionAsync(() => Assert.That(component.FindAll(".diagram-compartment"), Is.Empty));
            Assert.That(retained.IsSelected, Is.False);
        }

        [Test]
        public async Task VerifyUpdateProjectionReplacesNestedGraphicalCompartment()
        {
            var nestedNode = DiagramTestFactory.Node(new PartUsage { ElementId = "nested", DeclaredName = "nested" });
            var child = new DiagramProjection([nestedNode], []);
            var shell = DiagramTestFactory.Node(new PartUsage { ElementId = "parent" }) with
            {
                Compartments = [new("graphical", [], GraphicalView: child)]
            };
            this.owner = this.diagrams.CreateViewModel(new DiagramProjection([shell], []), this.selection);
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, this.owner));
            Assert.That(component.FindComponents<DiagramCanvas>(), Has.Count.EqualTo(1));
            var nestedOwner = this.owner.GetNestedView(shell.Occurrence.Id, child);
            var replacementChild = new DiagramProjection([nestedNode with { Name = nestedNode.Name with { Declaration = "replacement nested" } }], []);
            var replacement = shell with { Compartments = [new("replacement graphical", [], GraphicalView: replacementChild)] };

            await component.InvokeAsync(() => this.owner.UpdateProjection(new DiagramProjection([replacement], [])));

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(component.FindComponents<DiagramCanvas>(), Has.Count.EqualTo(1));
                    Assert.That(component.Find("[aria-label='replacement graphical']").TextContent, Does.Contain("replacement nested"));
                    Assert.That(component.FindAll("[aria-label='graphical']"), Is.Empty);
                }
            });
            Assert.That(() => nestedOwner.Select(nestedNode.Occurrence.Element), Throws.TypeOf<ObjectDisposedException>());

            await component.InvokeAsync(() => this.owner.UpdateProjection(new DiagramProjection([replacement with { Compartments = [] }], [])));

            await component.WaitForAssertionAsync(() => Assert.That(component.FindComponents<DiagramCanvas>(), Is.Empty));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyPlacementRendersSelectedCompartmentsAndRetainsOccurrenceState(bool repeatSelectedParent)
        {
            var root = new Package();
            var first = new PartUsage { ElementId = "selected-parent", DeclaredName = "first" };
            var second = new PartUsage { ElementId = "second-parent", DeclaredName = "second" };
            var attribute = new AttributeUsage { ElementId = "selected-attribute", DeclaredName = "mass" };
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, first);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, second);
            BrowserAcceptanceModelTestFactory.Own<FeatureMembership>(first, attribute);
            var dependency = new Dependency();
            dependency.Client.Add(first);
            dependency.Supplier.Add(second);
            BrowserAcceptanceModelTestFactory.AddRelationship(root, dependency);
            var initial = DiagramTestFactory.Create([first, second, dependency]);
            var nested = DiagramTestFactory.Create([new PartUsage { ElementId = "nested-placement" }]);
            var shell = (DiagramShellPresentation)initial.Nodes[0];
            initial = initial with { Nodes = initial.Nodes.SetItem(0, shell with { NestedView = nested }) };
            this.owner = this.diagrams.CreateViewModel(initial, this.selection);
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, this.owner));
            var retainedNode = this.owner.GetNodeViewModel(shell.Occurrence.Id);
            var retainedRow = retainedNode.Compartments[0].Rows[0].Selection;
            var retainedEdge = this.owner.GetEdgeViewModel(initial.Edges[0].Id);
            var retainedNested = this.owner.GetNestedView(shell.Occurrence.Id, nested);
            var relationships = root.OwnedRelationship.ToArray();
            var moved = false;
            var resized = false;
            await component.InvokeAsync(() =>
            {
                moved = this.owner.MoveNode(shell.Occurrence.Id, 320.5, 118.75);
                resized = this.owner.ResizeNode(shell.Occurrence.Id, 340.25, 220.5);
                this.owner.SetViewport(-21.75, 40.5, 1.25, false);
            });
            using (Assert.EnterMultipleScope())
            {
                Assert.That(moved, Is.True);
                Assert.That(resized, Is.True);
            }
            await component.Find("[data-element-id='selected-attribute']").ClickAsync(new MouseEventArgs { Detail = 0 });
            Assert.That(this.selection.SelectedElement, Is.SameAs(attribute));
            var added = false;

            await component.InvokeAsync(() => added = this.owner.AddElement(repeatSelectedParent ? first : new PartUsage(), 510.125, 310.5).IsAccepted);

            await component.WaitForAssertionAsync(() =>
            {
                var renderedRows = component.FindAll(".diagram-row-select[data-element-id='selected-attribute']");
                var currentRow = retainedNode.Compartments[0].Rows[0].Selection;
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(added, Is.EqualTo(!repeatSelectedParent));
                    Assert.That(this.owner.Projection.Nodes, Has.Length.EqualTo(repeatSelectedParent ? 2 : 3));
                    Assert.That(this.owner.Projection.Edges, Has.Length.EqualTo(1));
                    Assert.That(this.owner.GetNodeViewModel(shell.Occurrence.Id), Is.SameAs(retainedNode));
                    Assert.That(currentRow, Is.SameAs(retainedRow));
                    Assert.That(currentRow.Element, Is.SameAs(attribute));
                    Assert.That(currentRow.IsSelected, Is.True);
                    Assert.That(this.selection.SelectedElement, Is.SameAs(attribute));
                    Assert.That(renderedRows, Has.Count.EqualTo(1));
                    Assert.That(renderedRows.All(row => row.GetAttribute("aria-pressed") == "true"), Is.True);
                    Assert.That(retainedNode.Position, Is.EqualTo(new DiagramPoint(320.5, 118.75)));
                    Assert.That(retainedNode.Size, Is.EqualTo(new DiagramSize(340.25, 220.5)));
                    Assert.That(this.owner.GetEdgeViewModel(initial.Edges[0].Id), Is.SameAs(retainedEdge));
                    Assert.That(this.owner.GetNestedView(shell.Occurrence.Id, nested), Is.SameAs(retainedNested));
                    Assert.That(this.owner.Viewport, Is.EqualTo(new DiagramViewport(-21.75, 40.5, 1.25, !repeatSelectedParent)));
                    Assert.That(root.OwnedRelationship, Is.EqualTo(relationships));
                    Assert.That(attribute.owner, Is.SameAs(first));
                }
            });
        }
    }
}
