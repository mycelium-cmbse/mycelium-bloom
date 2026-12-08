// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramDropProjectionTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Diagram
{
    using System;
    using System.Collections.Immutable;
    using System.Linq;

    using Microsoft.Extensions.DependencyInjection;

    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Core.Types;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class DiagramDropProjectionTestFixture
    {
        [Test]
        public void VerifyRepeatedPlacementIsRejectedBeforeProjectionWork()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = new CountingProjector(provider.GetServices<IDiagramNodeFactory>(), provider.GetServices<IDiagramEdgeFactory>());
            var element = new PartUsage();
            var projection = projector.Create([element]);
            projector.EdgePasses = 0;

            var result = projector.AddElement(projection, element, new DiagramPoint(40, 50), out var occurrenceId);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.CanAddElement(projection, element), Is.False);
                Assert.That(projector.GetElementDropRejectionReason(projection, element), Is.EqualTo("This element is already present in this diagram."));
                Assert.That(result, Is.Null);
                Assert.That(occurrenceId, Is.EqualTo(Guid.Empty));
                Assert.That(projector.EdgePasses, Is.Zero);
                Assert.That(projection.Nodes, Has.Length.EqualTo(1));
                Assert.That(projection.Nodes[0].Occurrence.Element, Is.SameAs(element));
                Assert.That(element.OwnedRelationship, Is.Empty);
            }
        }

        [Test]
        public void VerifyInlineNotationAndNestedDiagramsDoNotReserveStandaloneNodes()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IGeneralViewProjector>();
            var parent = new PartUsage();
            var port = new PortUsage();
            var attribute = new AttributeUsage();
            var child = new PartUsage();
            BrowserAcceptanceModelTestFactory.Own<FeatureMembership>(parent, port);
            BrowserAcceptanceModelTestFactory.Own<FeatureMembership>(parent, attribute);
            var shell = (DiagramShellPresentation)projector.Node(parent);
            var nested = projector.Create([child]);
            var compartmentView = projector.Create([attribute]);
            shell = shell with
            {
                NestedView = nested,
                Compartments = shell.Compartments.Add(new("graphical", [], GraphicalView: compartmentView))
            };
            var projection = new DiagramProjection([shell], []);

            foreach (var element in new IElement[] { port, attribute, child })
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(projector.CanAddElement(projection, element), Is.True);
                    Assert.That(projector.GetElementDropRejectionReason(projection, element), Is.Null);
                }

                var placed = projector.AddElement(projection, element, new DiagramPoint(40, 50), out var id);
                Assert.That(placed, Is.Not.Null);

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(placed.Nodes[1].Occurrence.Element, Is.SameAs(element));
                    Assert.That(placed.Nodes[1].Occurrence.Id, Is.EqualTo(id));
                    Assert.That(projector.CanAddElement(placed, element), Is.False);
                    Assert.That(projector.GetElementDropRejectionReason(placed, element), Is.EqualTo("This element is already present in this diagram."));
                    Assert.That(() => DiagramProjectionValidator.Validate(placed), Throws.Nothing);
                    Assert.That(placed.Nodes[0], Is.SameAs(shell));
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(shell.Boundary[0].Element, Is.SameAs(port));
                Assert.That(shell.Compartments[0].Rows[0].Element, Is.SameAs(attribute));
                Assert.That(shell.NestedView, Is.SameAs(nested));
                Assert.That(shell.Compartments[1].GraphicalView, Is.SameAs(compartmentView));
            }
        }

        [Test]
        public void VerifyEqualIdentifiersFromDifferentCanonicalModelsRemainPlaceable()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IGeneralViewProjector>();
            var first = new PartUsage { ElementId = "shared-id" };
            var second = new PartUsage { Id = first.Id, ElementId = first.ElementId };
            var projection = projector.Create([first]);

            var placed = projector.AddElement(projection, second, new DiagramPoint(40, 50), out _);

            Assert.That(placed, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(placed.Nodes[0].Occurrence.Element, Is.SameAs(first));
                Assert.That(placed.Nodes[1].Occurrence.Element, Is.SameAs(second));
                Assert.That(projector.GetElementDropRejectionReason(projection, second), Is.Null);
                Assert.That(() => DiagramProjectionValidator.Validate(placed), Throws.Nothing);
            }
        }

        [Test]
        public void VerifyNullElementIsRejectedBeforeOccurrenceConstruction()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IDiagramElementProjector>();
            var projection = new DiagramProjection([], []);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.CanAddElement(projection, null), Is.False);
                Assert.That(projector.GetElementDropRejectionReason(projection, null), Is.Null);
                Assert.That(projector.AddElement(projection, null, new DiagramPoint(10, 20), out _), Is.Null);
                Assert.That(projection.Nodes, Is.Empty);
                Assert.That(projection.Edges, Is.Empty);
            }
        }

        [TestCase(24, 0, TestName = "VerifySinglePassForNormalDiagram")]
        [TestCase(90, 0, TestName = "VerifySinglePassForLargerDiagram")]
        [TestCase(199, 0, TestName = "VerifySinglePassAtSupportedNodeLimit")]
        [TestCase(24, 5000, TestName = "VerifySinglePassStillTraversesUnrepresentedOwnedElements")]
        public void VerifyOccurrenceProjectionUsesOnePass(int uniqueElements, int unrepresentedElements)
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var factoryCalls = 0;
            var factories = DiagramEdgeFactories.CreateDefault().Select(factory => factory.ElementType == typeof(IRedefinition)
                ? new DiagramEdgeFactory<IRedefinition>(_ => { factoryCalls++; return DiagramEdgeNotations.Redefinition; })
                : factory).ToArray();
            var projector = new CountingProjector(provider.GetServices<IDiagramNodeFactory>(), factories);
            var package = new Package();
            var target = new PartUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, target);
            var sources = Enumerable.Range(0, uniqueElements).Select(_ => new PartUsage()).ToArray();

            foreach (var source in sources)
            {
                BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, source);
                BrowserAcceptanceModelTestFactory.AddRelationship(source, new Redefinition { RedefiningFeature = source, RedefinedFeature = target });
            }

            for (var index = 0; index < unrepresentedElements; index++)
            {
                BrowserAcceptanceModelTestFactory.Own<OwningMembership>(package, new PartUsage());
            }

            var initial = projector.Create(sources);
            projector.EdgePasses = 0;
            factoryCalls = 0;
            var ownedElements = CountingProjector.CountOwnedElements(package);

            var result = projector.AddElement(initial, target, new DiagramPoint(300.328125, 200.666), out _);

            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.EdgePasses, Is.EqualTo(1));
                Assert.That(ownedElements, Is.EqualTo(uniqueElements + unrepresentedElements + 2));
                Assert.That(factoryCalls, Is.LessThanOrEqualTo(uniqueElements * 2));
                Assert.That(result.Nodes, Has.Length.EqualTo(uniqueElements + 1));
                Assert.That(result.Edges, Has.Length.EqualTo(uniqueElements));
                Assert.That(result.Edges.Select(edge => (edge.Element, edge.Source, edge.Target)).Distinct().Count(), Is.EqualTo(result.Edges.Length));
                Assert.That(result.Nodes.Take(initial.Nodes.Length), Is.EqualTo(initial.Nodes));
            }

        }

        [Test]
        public void VerifyDifferentBoundaryFeaturesOnOneOccurrenceRetainSeparateAnnotationEdges()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IGeneralViewProjector>();
            var owner = new PartUsage();
            var first = new PortUsage();
            var second = new PortUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(owner, first);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(owner, second);
            var comment = new Comment();
            BrowserAcceptanceModelTestFactory.AddRelationship(comment, new Annotation { AnnotatedElement = first });
            BrowserAcceptanceModelTestFactory.AddRelationship(comment, new Annotation { AnnotatedElement = second });
            var initial = projector.Create([owner]);

            var result = projector.AddElement(initial, comment, new DiagramPoint(20, 30), out _);

            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Edges, Has.Length.EqualTo(2));
                Assert.That(result.Edges.Select(edge => edge.Source).Distinct().Count(), Is.EqualTo(1));
                Assert.That(result.Edges.Select(edge => edge.Target).Distinct().Count(), Is.EqualTo(1));
                Assert.That(result.Edges.Select(edge => edge.TargetFeature), Is.EquivalentTo(new IElement[] { first, second }));
                Assert.That(result.Edges, Has.All.Property(nameof(DiagramEdgePresentation.Element)).SameAs(comment));
                Assert.That(owner.OwnedRelationship, Has.Count.EqualTo(2));
                Assert.That(comment.OwnedRelationship, Has.Count.EqualTo(2));
            }
        }

        [Test]
        public void VerifyExistingEdgesAndPresentationAreRetainedWhenAddingOnlyRequiredCombinations()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IGeneralViewProjector>();
            var first = new PartUsage();
            var second = new PartUsage();
            var relationship = new Redefinition { RedefiningFeature = first, RedefinedFeature = second };
            var third = new PartUsage();
            var additional = new Redefinition { RedefiningFeature = third, RedefinedFeature = second };
            var root = new Package();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, first);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, second);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, third);
            BrowserAcceptanceModelTestFactory.AddRelationship(third, additional);
            var initial = projector.Create([first, second, relationship]);
            var retained = initial.Edges.Single() with { Bends = [new DiagramPoint(100, 200)] };
            initial = initial with { Edges = [retained] };

            var result = projector.AddElement(initial, third, new DiagramPoint(20, 30), out _);

            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Edges, Has.Length.EqualTo(2));
                Assert.That(result.Edges[0], Is.SameAs(retained));
                Assert.That(result.Edges[0].Bends, Is.EqualTo(retained.Bends));
                Assert.That(result.Edges[1].Element, Is.SameAs(additional));
                Assert.That(result.Edges[1].Source, Is.EqualTo(result.Nodes[2].Occurrence.Id));
                Assert.That(result.Edges[1].Target, Is.EqualTo(result.Nodes[1].Occurrence.Id));
                Assert.That(first.OwnedRelationship, Is.Empty);
                Assert.That(second.OwnedRelationship, Is.Empty);
            }
        }

        [Test]
        public void VerifyDiscoveryReadsCrossPackageRelationshipsAndEndpointEditsAtPlacementTime()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IGeneralViewProjector>();
            var root = new Package();
            var firstPackage = new Package();
            var secondPackage = new Package();
            var relationshipPackage = new Package();
            var source = new PartUsage();
            var originalTarget = new PartUsage();
            var currentTarget = new PartUsage();
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, firstPackage);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, secondPackage);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(root, relationshipPackage);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(firstPackage, source);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(secondPackage, originalTarget);
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(secondPackage, currentTarget);
            var initial = projector.Create([source]);
            var relationship = new Dependency();
            relationship.Client.Add(source);
            relationship.Supplier.Add(originalTarget);
            BrowserAcceptanceModelTestFactory.AddRelationship(firstPackage, relationship);
            relationship.Supplier.Clear();
            relationship.Supplier.Add(currentTarget);
            BrowserAcceptanceModelTestFactory.AddRelationship(relationshipPackage, relationship);

            var withoutEndpoint = projector.AddElement(initial, originalTarget, new DiagramPoint(20, 30), out _);
            Assert.That(withoutEndpoint.Edges, Is.Empty);
            var connected = projector.AddElement(withoutEndpoint, currentTarget, new DiagramPoint(40, 50), out _);
            var edge = connected.Edges.Single();
            var repeated = projector.AddElement(connected, source, new DiagramPoint(60, 70), out var rejectedId);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(source.OwnedRelationship, Is.Empty);
                Assert.That(currentTarget.OwnedRelationship, Is.Empty);
                Assert.That(firstPackage.OwnedRelationship, Does.Not.Contain(relationship));
                Assert.That(relationshipPackage.OwnedRelationship, Does.Contain(relationship));
                Assert.That(edge.Element, Is.SameAs(relationship));
                Assert.That(edge.Source, Is.EqualTo(connected.Nodes[0].Occurrence.Id));
                Assert.That(edge.Target, Is.EqualTo(connected.Nodes[2].Occurrence.Id));
                Assert.That(repeated, Is.Null);
                Assert.That(rejectedId, Is.EqualTo(Guid.Empty));
                Assert.That(connected.Edges.Single(), Is.SameAs(edge));
                Assert.That(relationship.Supplier.Single(), Is.SameAs(currentTarget));
            }
        }

        private sealed class CountingProjector(System.Collections.Generic.IEnumerable<IDiagramNodeFactory> factories,
            System.Collections.Generic.IEnumerable<IDiagramEdgeFactory> edges) : GeneralViewProjector(factories, edges)
        {
            public int EdgePasses { get; set; }

            public static int CountOwnedElements(IElement root) => OwnedElements([root]).Count();

            protected override ImmutableArray<DiagramEdgePresentation> ProjectEdges(IElement[] source, ImmutableArray<DiagramNodePresentation> nodes, ref bool omitted)
            {
                this.EdgePasses++;
                return base.ProjectEdges(source, nodes, ref omitted);
            }
        }
    }
}
