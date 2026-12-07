// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramDropTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Diagram
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using System.Threading.Tasks;

    using Blazor.Diagrams.Core.Anchors;
    using Blazor.Diagrams.Core.Geometry;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.UI.Organisms.Diagram;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
    using Mycelium.SDK;

    using ReactiveUI;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Connections;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class DiagramDropTestFixture : BunitContext
    {
        private readonly DiagramTestServices diagrams = new();

        public DiagramDropTestFixture() => this.Services.AddApplicationServices();

        [TearDown]
        public void DisposeDiagramServices() => this.diagrams.Dispose();

        [Test]
        public async Task VerifyNestedReadOnlyDropZoneDoesNotRenderForSessionChanges()
        {
            using var selection = new ContextAwareService();
            var projection = DiagramTestFactory.Create([new PartUsage()]);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            var nested = owner.GetNestedView(projection.Nodes[0].Occurrence.Id, new DiagramProjection([], []));
            Assert.That(nested.IsReadOnly, Is.True);
            this.SetRendererInfo(new RendererInfo("Static", false));
            using var canvas = this.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, nested).Add(value => value.IsNested, true));
            var zone = canvas.FindComponent<DiagramDropZone>();
            var initial = zone.RenderCount;
            var session = this.Services.GetRequiredService<IDragSession>();
            var payload = new ElementDragPayload(new PartUsage());
            await canvas.InvokeAsync(() => session.Begin(payload));
            var afterStart = zone.RenderCount;
            await canvas.InvokeAsync(() => session.End(payload));
            var afterEnd = zone.RenderCount;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(new[] { initial, afterStart, afterEnd }, Is.EqualTo(new[] { initial, initial, initial }));
                Assert.That(zone.Instance.AcceptsCurrent, Is.False);
                Assert.That(zone.Instance.CurrentDropHint, Is.Null);
                Assert.That(zone.Instance.PreviewSize, Is.Null);
                Assert.That(nested.Projection.Nodes, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyReorderedProjectorReturnsExactOccurrenceAndRejectsRepeatedPlacementFeedback()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var initial = DiagramTestFactory.Create([new PartUsage()]);
            using var provider = DiagramTestServices.CreateCollection(selection)
                .AddSingleton<IDiagramElementProjector>(services =>
                    new PrependingProjector(services.GetServices<IDiagramNodeFactory>(), services.GetServices<IDiagramEdgeFactory>()))
                .BuildServiceProvider();
            using var scope = provider.CreateScope();
            using var owner = scope.ServiceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(initial);
            owner.SetViewport(0, 0, 1);
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 1000, 700));
            var feedback = new List<Guid>();
            using var zone = this.Render<DiagramDropZone>(parameters => parameters.Add(value => value.Target, owner)
                .Add(value => value.Renderer, renderer).Add(value => value.ChildContent, _ => _ => { })
                .Add(value => value.DropAccepted, (Guid id) => feedback.Add(id)));
            var firstAccepted = await this.DropAsync(zone, element, 30.125, 45.25);
            var firstOccurrence = owner.Projection.Nodes[0].Occurrence;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstAccepted, Is.True);
                Assert.That(feedback, Is.EqualTo(new[] { firstOccurrence.Id }));
                Assert.That(firstOccurrence.Element, Is.SameAs(element));
                Assert.That(firstOccurrence.X, Is.EqualTo(30.125));
                Assert.That(firstOccurrence.Y, Is.EqualTo(45.25));
                Assert.That(owner.Projection.Nodes[^1], Is.SameAs(initial.Nodes[0]));
            }

            var otherElement = new PartUsage();
            var secondAccepted = await this.DropAsync(zone, otherElement, 60.25, 70.5);
            var secondOccurrence = owner.Projection.Nodes[0].Occurrence;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(secondAccepted, Is.True);
                Assert.That(secondOccurrence.Element, Is.SameAs(otherElement));
                Assert.That(secondOccurrence.Id, Is.Not.EqualTo(firstOccurrence.Id));
                Assert.That(feedback, Is.EqualTo(new[] { firstOccurrence.Id, secondOccurrence.Id }));
                Assert.That(owner.Projection.Nodes[1].Occurrence, Is.SameAs(firstOccurrence));
                Assert.That(owner.Projection.Nodes[^1], Is.SameAs(initial.Nodes[0]));
            }

            var retained = owner.Projection;
            var duplicateAccepted = await this.DropAsync(zone, element, 90.5, 100.75);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(duplicateAccepted, Is.False);
                Assert.That(owner.Projection, Is.SameAs(retained));
                Assert.That(feedback, Is.EqualTo(new[] { firstOccurrence.Id, secondOccurrence.Id }));
                Assert.That(this.Services.GetRequiredService<IDragSession>().Current, Is.Null);
            }
        }

        [Test]
        public void VerifyPlacementContractReturnsTypedSuccessAndRejection()
        {
            using var selection = new ContextAwareService();
            using var provider = DiagramTestServices.CreateCollection(selection).BuildServiceProvider();
            using var scope = provider.CreateScope();
            using var owner = scope.ServiceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(new DiagramProjection([], []));
            IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult> typed = owner;
            IDropTarget<ElementDragPayload, DiagramPoint, DropResult> covariant = typed;
            var element = new PartUsage();
            var payload = new ElementDragPayload(element);
            DiagramPlacementResult accepted = typed.Accept(payload, new DiagramPoint(30, 40));
            var occurrence = owner.Projection.Nodes[0].Occurrence;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(covariant, Is.SameAs(typed));
                Assert.That(accepted.IsAccepted, Is.True);
                Assert.That(accepted.OccurrenceId, Is.EqualTo(occurrence.Id));
                Assert.That(occurrence.Element, Is.SameAs(element));
            }

            owner.IsReadOnly = true;
            DiagramPlacementResult rejected = typed.Accept(payload, new DiagramPoint(50, 60));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected.IsAccepted, Is.False);
                Assert.That(rejected.OccurrenceId, Is.EqualTo(Guid.Empty));
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Nodes[0].Occurrence, Is.SameAs(occurrence));
            }
        }

        [Test]
        public void VerifyPlacementAvailabilityFollowsLiveToolAndEditingPolicy()
        {
            using var selection = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), selection);
            var observed = new List<bool>();
            using var subscription = owner.WhenAnyValue(view => view.CanAddElements).Subscribe(observed.Add);
            owner.IsReadOnly = true;
            Assert.That(owner.AddElement(new PartUsage(), 10, 20).IsAccepted, Is.False);
            owner.IsReadOnly = false;
            owner.Tools.TryActivate(DiagramToolDefaults.Pan);
            owner.Tools.TryActivate(DiagramToolDefaults.Move);
            selection.LifecycleState = ProjectLifecycleKind.Archived;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(observed, Is.EqualTo((bool[])[true, false, true, false, true, false]));
                Assert.That(owner.Projection.Nodes, Is.Empty);
                Assert.That(owner.CanAddElements, Is.False);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyPlacementUsesCustomToolCapability(bool allowsElementDrop)
        {
            var tool = new DiagramToolDefinition("place-existing", "Place existing element", "mouse-pointer-2") { AllowsElementDrop = allowsElementDrop };
            var catalogue = DiagramTestServices.CreateCatalogue(tool);
            var layout = new DiagramToolLayout([new(tool.Id), new(DiagramToolDefaults.Pan)], tool.Id, DiagramToolDefaults.Pan);
            using var selection = new ContextAwareService { LifecycleState = ProjectLifecycleKind.Open };
            var projection = new DiagramProjection([], []);
            using var owner = this.diagrams.CreateViewModel(projection, selection, catalogue, layout);
            var element = new PartUsage();
            Assert.That(owner.Tools.Active.Tool, Is.SameAs(tool));

            var added = owner.AddElement(element, 30, 40).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.CanAddElements, Is.EqualTo(allowsElementDrop));
                Assert.That(added, Is.EqualTo(allowsElementDrop));
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(allowsElementDrop ? 1 : 0));
            }

            if (allowsElementDrop)
            {
                Assert.That(owner.Projection.Nodes[0].Occurrence.Element, Is.SameAs(element));
            }
            else
            {
                Assert.That(owner.Projection, Is.SameAs(projection));
            }
        }

        [Test]
        public void VerifyTemporaryPanDeniesPlacementAndRestoresCustomToolPermission()
        {
            var tool = new DiagramToolDefinition("place-existing", "Place existing element", "mouse-pointer-2") { AllowsElementDrop = true };
            var catalogue = DiagramTestServices.CreateCatalogue(tool);
            var layout = new DiagramToolLayout([new(tool.Id), new(DiagramToolDefaults.Pan)], tool.Id, DiagramToolDefaults.Pan);
            using var selection = new ContextAwareService { LifecycleState = ProjectLifecycleKind.Open };
            var projection = new DiagramProjection([], []);
            using var owner = this.diagrams.CreateViewModel(projection, selection, catalogue, layout);
            var active = owner.Tools.Active;
            var navigation = owner.Tools.Navigation;
            var element = new PartUsage();
            var observed = new List<bool>();
            using var subscription = owner.WhenAnyValue(view => view.CanAddElements).Subscribe(observed.Add);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(active.Tool, Is.SameAs(tool));
                Assert.That(navigation, Is.Not.Null);
            }

            owner.Tools.Temporary = navigation;

            var denied = owner.AddElement(element, 30, 40).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.Tools.Effective, Is.SameAs(navigation));
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(denied, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }

            owner.Tools.Temporary = null;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.Tools.Effective, Is.SameAs(active));
                Assert.That(owner.CanAddElements, Is.True);
                Assert.That(observed, Is.EqualTo((bool[])[true, false, true]));
            }

            var added = owner.AddElement(element, 30, 40).IsAccepted;
            Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(1));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.True);
                Assert.That(owner.Projection.Nodes[0].Occurrence.Element, Is.SameAs(element));
            }
        }

        [TestCase(ProjectLifecycleKind.Open, true)]
        [TestCase(ProjectLifecycleKind.Review, false)]
        [TestCase(ProjectLifecycleKind.Archived, false)]
        public void VerifyPlacementMutationRejectsEditingProhibitionWithoutChangingActiveTool(ProjectLifecycleKind lifecycle, bool readOnly)
        {
            var tool = new DiagramToolDefinition("place-existing", "Place existing element", "mouse-pointer-2")
            {
                AllowsElementDrop = true,
                RequiresEditableDiagram = false
            };
            var catalogue = DiagramTestServices.CreateCatalogue(tool);
            var layout = new DiagramToolLayout([new(tool.Id), new(DiagramToolDefaults.Pan)], tool.Id, DiagramToolDefaults.Pan);
            using var selection = new ContextAwareService { LifecycleState = ProjectLifecycleKind.Open };
            var projection = new DiagramProjection([], []);
            using var owner = this.diagrams.CreateViewModel(projection, selection, catalogue, layout);
            var active = owner.Tools.Active;
            var viewport = owner.Viewport;
            var element = new PartUsage();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(active.Tool, Is.SameAs(tool));
                Assert.That(owner.CanAddElements, Is.True);
            }

            owner.IsReadOnly = readOnly;
            selection.LifecycleState = lifecycle;

            var added = owner.AddElement(element, 30, 40).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.Tools.Effective, Is.SameAs(active));
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(added, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.Viewport, Is.SameAs(viewport));
            }

            owner.Tools.Temporary = owner.Tools.Navigation;
            owner.Tools.Temporary = null;

            var stillDenied = owner.AddElement(element, 30, 40).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.Tools.Effective, Is.SameAs(active));
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(stillDenied, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.Viewport, Is.SameAs(viewport));
            }
        }

        [Test]
        public async Task VerifyDropRetainsResizedGeometryAndCanonicalBoundaryConnections()
        {
            using var selection = new ContextAwareService();
            var package = new Package();
            var source = new PartUsage();
            var target = new PartUsage();
            var port = new PortUsage();
            var connector = new ConnectionUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, source);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, target);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(source, port);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, connector);

            foreach (var endpoint in new IFeature[] { port, target })
            {
                var end = new Feature { IsEnd = true };
                BrowserAcceptanceModelTestFactory.Own<EndFeatureMembership>(connector, end);
                BrowserAcceptanceModelTestFactory.AddRelationship(end, new ReferenceSubsetting { ReferencedFeature = endpoint });
            }

            var owned = package.OwnedRelationship.ToArray();
            var projection = DiagramTestFactory.Create([source]);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            owner.SetViewport(20, 30, 2);
            var state = owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id);
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 1000, 700));
            Assert.That(owner.ResizeNode(projection.Nodes[0].Occurrence.Id, 400, 300), Is.True);

            using var dropZone = this.CreateDropZone(owner, renderer);
            var added = await this.DropAsync(dropZone, target, 340, 190);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.True);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(2));
                Assert.That(renderer.Diagram.Links, Has.Count.EqualTo(1));
            }

            var native = (DiagramNodeModel)renderer.Diagram.Nodes[0];
            var placed = owner.GetNodeViewModel(owner.Projection.Nodes[1].Occurrence.Id);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(native.ViewModel, Is.SameAs(state));
                Assert.That(native.Size, Is.EqualTo(new Size(400, 300)));
                Assert.That(native.Ports, Has.Count.EqualTo(1));
                Assert.That(renderer.Diagram.Links[0].Source, Is.TypeOf<SinglePortAnchor>());
                Assert.That(placed.Position, Is.EqualTo(new DiagramPoint(160, 80)));
                Assert.That(placed.CanResize, Is.True);
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(((SinglePortAnchor)renderer.Diagram.Links[0].Source).Port, Is.SameAs(native.Ports[0]));
                Assert.That(native.Ports[0].Position, Is.EqualTo(new Point(native.Position.X + 394, native.Position.Y + 144)));
                Assert.That(((IDiagramBoundaryPortModel)native.Ports[0]).ViewModel.Element, Is.SameAs(port));
                Assert.That(owner.Projection.Edges[0].Element, Is.SameAs(connector));
            }

            Assert.That(placed.ResizeBy(20, 10), Is.True);
            var repeated = await this.DropAsync(dropZone, target, 500, 200);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(repeated, Is.False);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(2));
                Assert.That(owner.Projection.Edges, Has.Length.EqualTo(1));
                Assert.That(placed.Size, Is.EqualTo(new DiagramSize(260, 170)));
                Assert.That(owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id), Is.SameAs(state));
                Assert.That(state.Size, Is.EqualTo(new DiagramSize(400, 300)));
                Assert.That(owner.Projection.Nodes.Select(node => node.Occurrence.Element), Is.EqualTo(new IElement[] { source, target }));
                Assert.That(owner.Projection.Edges, Has.All.Property("Element").SameAs(connector));
                Assert.That(package.OwnedRelationship, Is.EqualTo(owned));
            }
        }

        [Test]
        public async Task VerifyResizeGestureAndTemporaryPanGuardPlacementWithoutChangingRetainedTool()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var projection = DiagramTestFactory.Create([new PartUsage()]);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            owner.SetViewport(0, 0, 1);
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 1000, 700));
            var active = owner.Tools.Active;
            var node = (DiagramNodeModel)renderer.Diagram.Nodes[0];
            renderer.Pointer.BeginResize(node, new Blazor.Diagrams.Core.Events.PointerEventArgs(100, 100, 0, 1, false, false, false, 1, 1, 1, 0, 0, 0, "mouse", true));

            using var dropZone = this.CreateDropZone(owner, renderer);
            var duringResize = await this.DropAsync(dropZone, element, 300, 200);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(renderer.Pointer.IsInteracting, Is.True);
                Assert.That(duringResize, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }

            renderer.Pointer.Cancel();
            renderer.Pointer.KeyChanged(" ", "Space", true);

            var duringPan = await this.DropAsync(dropZone, element, 300, 200);
            var resized = owner.ResizeNode(projection.Nodes[0].Occurrence.Id, 400, 300);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(node.ViewModel.CanResize, Is.True);
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(duringPan, Is.False);
                Assert.That(resized, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }

            renderer.Pointer.KeyChanged(" ", "Space", false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.Tools.Effective, Is.SameAs(active));
                Assert.That(owner.CanAddElements, Is.True);
            }

            var restored = await this.DropAsync(dropZone, element, 300, 200);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(restored, Is.True);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(2));
            }
        }

        [Test]
        public void VerifyRepeatedDropsPreserveExistingNodesAndConnectors()
        {
            using var selection = new ContextAwareService();
            var source = new PartUsage();
            var target = new PartUsage();
            var relationship = new Redefinition { RedefiningFeature = source, RedefinedFeature = target };
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([source, target, relationship]), selection);
            Assert.That(owner.AddElement(target, 300, 400).IsAccepted, Is.False);
            var added = owner.AddElement(source, 600, 400).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.False);
                Assert.That(owner.Projection.Edges, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Edges.Select(edge => (edge.Element, edge.Source, edge.Target)).Distinct().Count(), Is.EqualTo(1));
                Assert.That(owner.Projection.Edges, Has.All.Property("Element").SameAs(relationship));
                Assert.That(owner.Projection.Nodes.Select(node => node.Occurrence.Element), Is.EqualTo(new[] { source, target }));
            }
        }
        [TestCase(0, 0, 100, -50, 2)]
        [TestCase(327.375, 94.625, -121.25, 83.875, 0.375)]
        [TestCase(620.125, 123.375, 77.625, -32.125, 1.75)]
        public async Task VerifyDropAtNativeZoomAndPanRetainsCanonicalObjectAcrossRemounts(double left, double top, double panX, double panY, double zoom)
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage { Id = Guid.NewGuid(), DeclaredName = "motor" };
            var selected = new PartUsage();
            selection.SelectedElement = selected;
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), selection);
            using (var renderer = this.diagrams.CreateRenderer(owner))
            {
                renderer.Diagram.SetContainer(new Rectangle(left, top, 1000.125, 700.625));
                owner.SetViewport(panX, panY, zoom, false);
                using var dropZone = this.CreateDropZone(owner, renderer);
                var accepted = await this.DropAsync(dropZone, element, left + panX + 120 * zoom, top + panY + 120 * zoom);
                Assert.That(accepted, Is.True);
                var occurrence = owner.Projection.Nodes.Single().Occurrence;

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(occurrence.Element, Is.SameAs(element));
                    Assert.That(owner.GetNodeViewModel(occurrence.Id).Position, Is.EqualTo(new DiagramPoint(120, 120)));
                    Assert.That(owner.Viewport, Is.EqualTo(new DiagramViewport(panX, panY, zoom, true)));
                    Assert.That(selection.SelectedElement, Is.SameAs(selected));
                    Assert.That(element.OwnedRelationship, Is.Empty);
                    Assert.That(renderer.Diagram.Nodes[0].Position, Is.EqualTo(new Point(120, 120)));
                }
            }

            using var remounted = this.diagrams.CreateRenderer(owner);
            Assert.That(remounted.Diagram.Nodes[0].Position, Is.EqualTo(new Point(120, 120)));
        }

        [Test]
        public void VerifyRepeatedDropRetainsExistingOccurrenceAndNestedState()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var child = DiagramTestFactory.Create([new PartUsage()]);
            var presentation = DiagramTestFactory.Node(element) with
            {
                Compartments = [new DiagramCompartmentPresentation("nested", [], GraphicalView: child)]
            };
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([presentation], []), selection);
            var state = owner.GetNodeViewModel(presentation.Occurrence.Id);
            owner.MoveNode(presentation.Occurrence.Id, 321, 654);
            var nested = owner.GetNestedView(presentation.Occurrence.Id, child);
            nested.SetViewport(12, 34, 0.5);
            Assert.That(owner.AddElement(element, -80, 90).IsAccepted, Is.False);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Nodes[0], Is.SameAs(presentation));
                Assert.That(owner.Projection.Nodes[0].Occurrence.Element, Is.SameAs(element));
                Assert.That(owner.GetNodeViewModel(presentation.Occurrence.Id), Is.SameAs(state));
                Assert.That(state.Position, Is.EqualTo(new DiagramPoint(321, 654)));
                Assert.That(owner.GetNestedView(presentation.Occurrence.Id, child), Is.SameAs(nested));
                Assert.That(nested.Viewport, Is.EqualTo(new DiagramViewport(12, 34, 0.5, true)));
            }
        }

        [TestCase(typeof(ConnectionUsage))]
        [TestCase(typeof(BindingConnectorAsUsage))]
        public void VerifyDropProjectsExistingOwnedBinaryConnectionWithoutSemanticChanges(Type connectorType)
        {
            using var selection = new ContextAwareService();
            var package = new Package();
            var source = new PartUsage();
            var target = new PartUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, source);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, target);
            var connector = (IElement)Activator.CreateInstance(connectorType);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, connector);
            foreach (var endpoint in new[] { source, target })
            {
                var end = new Feature { IsEnd = true };
                BrowserAcceptanceModelTestFactory.Own<EndFeatureMembership>(connector, end);
                BrowserAcceptanceModelTestFactory.AddRelationship(end, new ReferenceSubsetting { ReferencedFeature = endpoint });
            }
            var owned = package.OwnedRelationship.ToArray();
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([source]), selection);
            Assert.That(owner.AddElement(target, 300, 400).IsAccepted, Is.True);
            var edge = owner.Projection.Edges.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(edge.Element, Is.SameAs(connector));
                Assert.That(edge.Source, Is.EqualTo(owner.Projection.Nodes[0].Occurrence.Id));
                Assert.That(edge.Target, Is.EqualTo(owner.Projection.Nodes[1].Occurrence.Id));
                Assert.That(package.OwnedRelationship, Is.EqualTo(owned));
                Assert.That(owner.Projection.HasOmittedContent, Is.False);
            }

            var added = owner.AddElement(target, 600, 400).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.False);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(2));
                Assert.That(owner.Projection.Edges, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Edges[0], Is.SameAs(edge));
                Assert.That(package.OwnedRelationship, Is.EqualTo(owned));
            }
        }

        [Test]
        public void VerifyRepeatedDropPreservesAlreadyRepresentedRelationshipWithoutOwnership()
        {
            using var selection = new ContextAwareService();
            var source = new PartUsage();
            var target = new PartUsage();
            var relationship = new Redefinition { RedefiningFeature = source, RedefinedFeature = target };
            var projection = DiagramTestFactory.Create([source, target, relationship]);
            using var owner = this.diagrams.CreateViewModel(projection, selection);

            var added = owner.AddElement(target, 600, 400).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.Projection.Edges, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Edges[0], Is.SameAs(projection.Edges[0]));
                Assert.That(owner.Projection.Edges[0].Element, Is.SameAs(relationship));
                Assert.That(owner.Projection.Edges[0].Target, Is.EqualTo(owner.Projection.Nodes[1].Occurrence.Id));
            }
        }

        [TestCase(typeof(ConnectionUsage))]
        [TestCase(typeof(BindingConnectorAsUsage))]
        [TestCase(typeof(Dependency))]
        public void VerifyDropFindsExistingRelationshipOwnedInSiblingNamespace(Type relationshipType)
        {
            using var selection = new ContextAwareService();
            var root = new Package();
            var sibling = new Package();
            var source = new PartUsage();
            var target = new PartUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, source);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, target);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, sibling);
            var relationship = (IElement)Activator.CreateInstance(relationshipType);

            if (relationship is Dependency dependency)
            {
                dependency.Client.Add(source);
                dependency.Supplier.Add(target);
                BrowserAcceptanceModelTestFactory.AddRelationship(sibling, dependency);
            }
            else
            {
                BrowserAcceptanceModelTestFactory.Own<OwningMembership>(sibling, relationship);

                foreach (var endpoint in new[] { source, target })
                {
                    var end = new Feature { IsEnd = true };
                    BrowserAcceptanceModelTestFactory.Own<EndFeatureMembership>(relationship, end);
                    BrowserAcceptanceModelTestFactory.AddRelationship(end, new ReferenceSubsetting { ReferencedFeature = endpoint });
                }
            }

            var rootOwned = root.OwnedRelationship.ToArray();
            var siblingOwned = sibling.OwnedRelationship.ToArray();
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([source]), selection);

            var added = owner.AddElement(target, 300, 400).IsAccepted;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added, Is.True);
                Assert.That(owner.Projection.Edges, Has.Length.EqualTo(1));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection.Edges[0].Element, Is.SameAs(relationship));
                Assert.That(root.OwnedRelationship, Is.EqualTo(rootOwned));
                Assert.That(sibling.OwnedRelationship, Is.EqualTo(siblingOwned));
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(2));
            }
        }

        [TestCase(ProjectLifecycleKind.Open, false, DiagramToolDefaults.Move, true)]
        [TestCase(ProjectLifecycleKind.Preparation, false, DiagramToolDefaults.Move, true)]
        [TestCase(ProjectLifecycleKind.Open, true, DiagramToolDefaults.Move, false)]
        [TestCase(ProjectLifecycleKind.Open, false, DiagramToolDefaults.Pan, false)]
        [TestCase(ProjectLifecycleKind.Archived, false, DiagramToolDefaults.Move, false)]
        public void VerifyDropUsesExistingLifecycleAndToolPolicy(ProjectLifecycleKind lifecycle, bool readOnly, string tool, bool accepted)
        {
            using var selection = new ContextAwareService { LifecycleState = lifecycle };
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), selection);
            owner.IsReadOnly = readOnly;
            owner.Tools.TryActivate(tool);
            Assert.That(owner.AddElement(new PartUsage(), 30, 40).IsAccepted, Is.EqualTo(accepted));
        }

        [Test]
        public void VerifyInvalidPlacementProjectionPreservesUninitializedViewportAndPresentation()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var projection = DiagramTestFactory.Create([element]);
            var invalid = projection with { Nodes = [projection.Nodes[0], projection.Nodes[0]] };
            var projector = new Mock<IDiagramElementProjector>(MockBehavior.Strict);
            projector.Setup(value => value.AddElement(projection, element, new DiagramPoint(30, 40), out It.Ref<Guid>.IsAny)).Returns(invalid);
            using var services = DiagramTestServices.CreateCollection(selection).AddSingleton(projector.Object).BuildServiceProvider();
            using var scope = services.CreateScope();
            using var owner = scope.ServiceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(projection);
            selection.SelectedElement = element;
            owner.SetViewport(12.5, -19.75, 0.75, false);
            var state = owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id);

            Assert.That(() => owner.AddElement(element, 30, 40), Throws.ArgumentException);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.Viewport, Is.EqualTo(new DiagramViewport(12.5, -19.75, 0.75, false)));
                Assert.That(owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id), Is.SameAs(state));
                Assert.That(selection.SelectedElement, Is.SameAs(element));
                Assert.That(element.OwnedRelationship, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyDuplicateHintUsesExistingFeedbackAndClearsAfterRejection()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var projection = DiagramTestFactory.Create([element]);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            this.SetRendererInfo(new RendererInfo("Static", false));
            using var canvas = this.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var session = this.Services.GetRequiredService<IDragSession>();
            var payload = new ElementDragPayload(element);
            await canvas.InvokeAsync(() => session.Begin(payload));
            await canvas.WaitForAssertionAsync(() =>
            {
                var hint = canvas.Find(".diagram-drop-hint");
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(hint.TextContent, Is.EqualTo("This element is already present in this diagram."));
                    Assert.That(hint.GetAttribute("role"), Is.EqualTo("status"));
                    Assert.That(canvas.FindComponent<DiagramDropZone>().Instance.AcceptsCurrent, Is.False);
                    Assert.That(canvas.FindAll(".diagram-drop-preview"), Is.Empty);
                }
            });

            await canvas.Find(".general-diagram-canvas").TriggerEventAsync("ondrop", new DragEventArgs());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty);
                Assert.That(session.Current, Is.Null);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }

            await canvas.InvokeAsync(() => session.Begin(payload));
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-hint"), Has.Count.EqualTo(1)));
            await canvas.InvokeAsync(() => owner.UpdateProjection(new DiagramProjection([], [])));
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyPanHintExplainsInternalDragsWithoutAuthorizingPlacement(bool temporary)
        {
            using var selection = new ContextAwareService();
            var projection = new DiagramProjection([], []);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            this.SetRendererInfo(new RendererInfo("Static", false));
            using var canvas = this.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var session = this.Services.GetRequiredService<IDragSession>();
            await canvas.InvokeAsync(() =>
            {
                if (temporary)
                {
                    owner.Tools.Temporary = owner.Tools.Navigation;
                }
                else
                {
                    owner.Tools.TryActivate(DiagramToolDefaults.Pan);
                }
            });
            Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty);
            await canvas.InvokeAsync(() => session.Begin(new ElementDragPayload(new PartUsage())));
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.Find(".diagram-drop-hint").TextContent, Does.Contain("Pan mode")));

            await canvas.Find(".general-diagram-canvas").TriggerEventAsync("ondrop", new DragEventArgs());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(session.Current, Is.Null);
                Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty);
            }

            await canvas.InvokeAsync(() => session.Begin(new ElementDragPayload(new PartUsage())));
            await canvas.InvokeAsync(() => owner.IsReadOnly = true);
            Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty);
            await canvas.InvokeAsync(() => owner.IsReadOnly = false);
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-hint"), Has.Count.EqualTo(1)));
            await canvas.InvokeAsync(() =>
            {
                owner.Tools.Temporary = null;
                owner.Tools.TryActivate(DiagramToolDefaults.Move);
            });
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-hint"), Is.Empty));
        }

        [TestCase(0.5, "width:120px;height:80px")]
        [TestCase(1.25, "width:300px;height:200px")]
        public async Task VerifyPlacementPreviewUsesViewportScaleAndReactiveAcceptance(double zoom, string expected)
        {
            using var selection = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), selection);
            owner.SetViewport(owner.Viewport.PanX, owner.Viewport.PanY, zoom);
            this.SetRendererInfo(new RendererInfo("Server", true));
            this.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            this.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 1000, 700));
            this.JSInterop.Mode = JSRuntimeMode.Loose;
            using var canvas = this.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var session = this.Services.GetRequiredService<IDragSession>();
            var payload = new ElementDragPayload(new PartUsage());
            await canvas.InvokeAsync(() => session.Begin(payload));
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.Find(".diagram-drop-preview").GetAttribute("style"), Is.EqualTo(expected)));

            await canvas.InvokeAsync(() => owner.IsReadOnly = true);
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-preview"), Is.Empty));
            await canvas.InvokeAsync(() => owner.IsReadOnly = false);
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.Find(".diagram-drop-preview").GetAttribute("style"), Is.EqualTo(expected)));
            await canvas.InvokeAsync(() => session.End(payload));
            await canvas.WaitForAssertionAsync(() => Assert.That(canvas.FindAll(".diagram-drop-preview"), Is.Empty));
            Assert.That(owner.Projection.Nodes, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyMissingNativeRendererOrGeometryRejectsAndCompletesTheDrag(bool missingRenderer)
        {
            using var selection = new ContextAwareService();
            var projection = new DiagramProjection([], []);
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            using var renderer = this.diagrams.CreateRenderer(owner);
            var feedback = 0;
            using var zone = this.Render<DiagramDropZone>(parameters => parameters.Add(value => value.Target, owner)
                .Add(value => value.Renderer, missingRenderer ? null : renderer).Add(value => value.ChildContent, _ => _ => { })
                .Add(value => value.DropAccepted, (Guid _) => feedback++));
            var session = this.Services.GetRequiredService<IDragSession>();
            await zone.InvokeAsync(() => session.Begin(new ElementDragPayload(new PartUsage())));

            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs { ClientX = 30, ClientY = 40 }));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.Viewport.IsInitialized, Is.False);
                Assert.That(session.Current, Is.Null);
                Assert.That(feedback, Is.Zero);
            }
        }

        [Test]
        public void VerifyUnavailableInvalidUnsupportedAndFullDropsPreserveProjection()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var projection = DiagramTestFactory.Create(Enumerable.Range(0, 200).Select(_ => new PartUsage()));
            using var owner = this.diagrams.CreateViewModel(projection, selection);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.AddElement(element, 1, 2).IsAccepted, Is.False);
                Assert.That(owner.AddElement(element, double.NaN, 2).IsAccepted, Is.False);
                Assert.That(owner.AddElement(null, 1, 2).IsAccepted, Is.False);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }
            using var empty = this.diagrams.CreateViewModel(new DiagramProjection([], []), selection);
            Assert.That(empty.AddElement(new ReferenceSubsetting(), 1, 2).IsAccepted, Is.False);
            empty.Dispose();
            Assert.That(empty.AddElement(element, 1, 2).IsAccepted, Is.False);
        }

        [Test]
        public void VerifyInvalidPlacementCannotInitializeViewportOrMutatePresentation()
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            var projection = DiagramTestFactory.Create([element]);
            var invalid = projection with { Nodes = projection.Nodes.Add(projection.Nodes[0]) };
            var projector = new Mock<IDiagramElementProjector>(MockBehavior.Strict);
            projector.Setup(value => value.AddElement(projection, element, new DiagramPoint(30, 40), out It.Ref<Guid>.IsAny)).Returns(invalid);
            using var provider = DiagramTestServices.CreateCollection(selection).AddSingleton(projector.Object).BuildServiceProvider();
            using var scope = provider.CreateScope();
            using var owner = scope.ServiceProvider.GetRequiredService<Func<DiagramProjection, IDiagramViewModel>>()(projection);
            var node = owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id);
            var viewport = owner.Viewport;
            selection.SelectedElement = element;

            Assert.That(() => owner.AddElement(element, 30, 40), Throws.ArgumentException);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id), Is.SameAs(node));
                Assert.That(owner.Viewport, Is.EqualTo(viewport));
                Assert.That(owner.Viewport.IsInitialized, Is.False);
                Assert.That(selection.SelectedElement, Is.SameAs(element));
                Assert.That(node.IsSelected, Is.True);
                Assert.That(element.OwnedRelationship, Is.Empty);
            }
        }

        private sealed class PrependingProjector(IEnumerable<IDiagramNodeFactory> nodes, IEnumerable<IDiagramEdgeFactory> edges) : GeneralViewProjector(nodes, edges)
        {
            public override DiagramProjection AddElement(DiagramProjection projection, IElement element, DiagramPoint position, out Guid occurrenceId)
            {
                var placed = base.AddElement(projection, element, position, out occurrenceId);

                if (placed is null)
                {
                    return null;
                }

                var created = occurrenceId;
                return placed with { Nodes = placed.Nodes.OrderBy(node => node.Occurrence.Id == created ? 0 : 1).ToImmutableArray() };
            }
        }

        private IRenderedComponent<DiagramDropZone> CreateDropZone(IDiagramViewModel owner, IDiagramRenderer renderer) =>
            this.Render<DiagramDropZone>(parameters => parameters.Add(zone => zone.Target, owner).Add(zone => zone.Renderer, renderer)
                .Add(zone => zone.ChildContent, _ => _ => { }));

        private async Task<bool> DropAsync(IRenderedComponent<DiagramDropZone> component, IElement element, double clientX, double clientY)
        {
            var session = this.Services.GetRequiredService<IDragSession>();
            var accepts = false;
            await component.InvokeAsync(() =>
            {
                session.Begin(new ElementDragPayload(element));
                accepts = component.Instance.AcceptsCurrent;
            });
            await component.InvokeAsync(() => component.Instance.DropAsync(new DragEventArgs { ClientX = clientX, ClientY = clientY }));
            return accepts;
        }
    }
}
