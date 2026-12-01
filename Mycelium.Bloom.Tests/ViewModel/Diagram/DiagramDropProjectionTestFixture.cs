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

        [TestCase(24, 1, TestName = "VerifySinglePassForNormalDiagram")]
        [TestCase(10, 9, TestName = "VerifySinglePassForRepeatedOccurrences")]
        [TestCase(199, 1, TestName = "VerifySinglePassAtSupportedNodeLimit")]
        public void VerifyOccurrenceProjectionUsesOnePass(int uniqueElements, int repetitions)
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

            var initial = projector.Create(sources);
            initial = initial with
            {
                Nodes = initial.Nodes.SelectMany(node => Enumerable.Range(0, repetitions).Select(index => index == 0 ? node
                    : node with { Occurrence = node.Occurrence with { Id = Guid.NewGuid(), X = index * 10 } })).ToImmutableArray()
            };
            projector.EdgePasses = 0;
            factoryCalls = 0;
            var clock = Stopwatch.StartNew();

            var result = projector.AddElement(initial, target, new DiagramPoint(300.328125, 200.666));

            clock.Stop();
            Assert.That(result, Is.Not.Null);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(projector.EdgePasses, Is.EqualTo(1));
                Assert.That(factoryCalls, Is.LessThanOrEqualTo(uniqueElements * 2));
                Assert.That(result.Nodes, Has.Length.EqualTo(uniqueElements * repetitions + 1));
                Assert.That(result.Edges, Has.Length.EqualTo(uniqueElements * repetitions));
                Assert.That(result.Edges.Select(edge => (edge.Element, edge.Source, edge.Target)).Distinct().Count(), Is.EqualTo(result.Edges.Length));
                Assert.That(result.Nodes.Take(initial.Nodes.Length), Is.EqualTo(initial.Nodes));
            }

            TestContext.Out.WriteLine($"occurrences={initial.Nodes.Length}; unique={uniqueElements}; edge-passes={projector.EdgePasses}; "
                + $"notation-calls={factoryCalls}; new-edges={result.Edges.Length}; elapsed-ms={clock.Elapsed.TotalMilliseconds:F3}");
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

        private sealed class CountingProjector(System.Collections.Generic.IEnumerable<IDiagramNodeFactory> factories,
            System.Collections.Generic.IEnumerable<IDiagramEdgeFactory> edges) : GeneralViewProjector(factories, edges)
        {
            public int EdgePasses { get; set; }

            protected override ImmutableArray<DiagramEdgePresentation> ProjectEdges(IElement[] source, ImmutableArray<DiagramNodePresentation> nodes, ref bool omitted)
            {
                this.EdgePasses++;
                return base.ProjectEdges(source, nodes, ref omitted);
            }
        }
    }
}
