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
    using System.Diagnostics;
    using System.Linq;

    using Microsoft.Extensions.DependencyInjection;

    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Packages;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Dependencies;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Parts;
    using SysML2.NET.Core.POCO.Systems.Ports;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class DiagramDropProjectionTestFixture
    {
        [Test]
        public void VerifyNullElementIsRejectedBeforeOccurrenceConstruction()
        {
            using var provider = DiagramTestServices.CreateCollection().BuildServiceProvider();
            var projector = provider.GetRequiredService<IDiagramElementProjector>();
            var projection = new DiagramProjection([], []);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.CanAddElement(projection, null), Is.False);
                Assert.That(projector.AddElement(projection, null, new DiagramPoint(10, 20)), Is.Null);
                Assert.That(projection.Nodes, Is.Empty);
                Assert.That(projection.Edges, Is.Empty);
            }
        }

        [TestCase(24, 1, 0, TestName = "VerifySinglePassForNormalDiagram")]
        [TestCase(10, 9, 0, TestName = "VerifySinglePassForRepeatedOccurrences")]
        [TestCase(199, 1, 0, TestName = "VerifySinglePassAtSupportedNodeLimit")]
        [TestCase(24, 1, 5000, TestName = "VerifySinglePassStillTraversesUnrepresentedOwnedElements")]
        public void VerifyOccurrenceProjectionUsesOnePass(int uniqueElements, int repetitions, int unrepresentedElements)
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
            initial = initial with
            {
                Nodes = initial.Nodes.SelectMany(node => Enumerable.Range(0, repetitions).Select(index => index == 0 ? node
                    : node with { Occurrence = node.Occurrence with { Id = Guid.NewGuid(), X = index * 10 } })).ToImmutableArray()
            };
            projector.EdgePasses = 0;
            projector.EdgeMilliseconds = 0;
            factoryCalls = 0;
            var ownershipClock = Stopwatch.StartNew();
            var ownedElements = CountingProjector.CountOwnedElements(package);
            ownershipClock.Stop();
            var clock = Stopwatch.StartNew();

            var result = projector.AddElement(initial, target, new DiagramPoint(300.328125, 200.666));

            clock.Stop();
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.EdgePasses, Is.EqualTo(1));
                Assert.That(ownedElements, Is.EqualTo(uniqueElements + unrepresentedElements + 2));
                Assert.That(factoryCalls, Is.LessThanOrEqualTo(uniqueElements * 2));
                Assert.That(result.Nodes, Has.Length.EqualTo(uniqueElements * repetitions + 1));
                Assert.That(result.Edges, Has.Length.EqualTo(uniqueElements * repetitions));
                Assert.That(result.Edges.Select(edge => (edge.Element, edge.Source, edge.Target)).Distinct().Count(), Is.EqualTo(result.Edges.Length));
                Assert.That(result.Nodes.Take(initial.Nodes.Length), Is.EqualTo(initial.Nodes));
            }

            TestContext.Out.WriteLine($"occurrences={initial.Nodes.Length}; unique={uniqueElements}; edge-passes={projector.EdgePasses}; "
                + $"ownership-elements={ownedElements}; ownership-walk-ms={ownershipClock.Elapsed.TotalMilliseconds:F3}; "
                + $"edge-projection-ms={projector.EdgeMilliseconds:F3}; notation-calls={factoryCalls}; new-edges={result.Edges.Length}; "
                + $"placement-ms={clock.Elapsed.TotalMilliseconds:F3}");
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

            var result = projector.AddElement(initial, comment, new DiagramPoint(20, 30));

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
            var initial = projector.Create([first, second, relationship]);
            var retained = initial.Edges.Single() with { Bends = [new DiagramPoint(100, 200)] };
            initial = initial with { Edges = [retained] };

            var result = projector.AddElement(initial, first, new DiagramPoint(20, 30));

            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Edges, Has.Length.EqualTo(2));
                Assert.That(result.Edges[0], Is.SameAs(retained));
                Assert.That(result.Edges[0].Bends, Is.EqualTo(retained.Bends));
                Assert.That(result.Edges[1].Element, Is.SameAs(relationship));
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

            var withoutEndpoint = projector.AddElement(initial, originalTarget, new DiagramPoint(20, 30));
            Assert.That(withoutEndpoint.Edges, Is.Empty);
            var connected = projector.AddElement(withoutEndpoint, currentTarget, new DiagramPoint(40, 50));
            var edge = connected.Edges.Single();
            var repeated = projector.AddElement(connected, source, new DiagramPoint(60, 70));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(source.OwnedRelationship, Is.Empty);
                Assert.That(currentTarget.OwnedRelationship, Is.Empty);
                Assert.That(firstPackage.OwnedRelationship, Does.Not.Contain(relationship));
                Assert.That(relationshipPackage.OwnedRelationship, Does.Contain(relationship));
                Assert.That(edge.Element, Is.SameAs(relationship));
                Assert.That(edge.Source, Is.EqualTo(connected.Nodes[0].Occurrence.Id));
                Assert.That(edge.Target, Is.EqualTo(connected.Nodes[2].Occurrence.Id));
                Assert.That(repeated.Edges, Has.Length.EqualTo(2));
                Assert.That(repeated.Edges[0], Is.SameAs(edge));
                Assert.That(repeated.Edges[1].Element, Is.SameAs(relationship));
                Assert.That(repeated.Edges[1].Source, Is.EqualTo(repeated.Nodes[3].Occurrence.Id));
                Assert.That(repeated.Edges[1].Target, Is.EqualTo(repeated.Nodes[2].Occurrence.Id));
                Assert.That(relationship.Supplier.Single(), Is.SameAs(currentTarget));
            }
        }

        private sealed class CountingProjector(System.Collections.Generic.IEnumerable<IDiagramNodeFactory> factories,
            System.Collections.Generic.IEnumerable<IDiagramEdgeFactory> edges) : GeneralViewProjector(factories, edges)
        {
            public int EdgePasses { get; set; }

            public double EdgeMilliseconds { get; set; }

            public static int CountOwnedElements(IElement root) => OwnedElements([root]).Count();

            protected override ImmutableArray<DiagramEdgePresentation> ProjectEdges(IElement[] source, ImmutableArray<DiagramNodePresentation> nodes, ref bool omitted)
            {
                this.EdgePasses++;
                var clock = Stopwatch.StartNew();
                var result = base.ProjectEdges(source, nodes, ref omitted);
                this.EdgeMilliseconds += clock.Elapsed.TotalMilliseconds;
                return result;
            }
        }
    }
}
