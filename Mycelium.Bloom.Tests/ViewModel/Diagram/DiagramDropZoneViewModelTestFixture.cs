// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramDropZoneViewModelTestFixture.cs" company="Starion Group S.A.">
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

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;

    using Moq;

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
    using Mycelium.Bloom.ViewModel.DragAndDrop;
    using Mycelium.SDK;

    using SysML2.NET.Core.POCO.Systems.Parts;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class DiagramDropZoneViewModelTestFixture
    {
        private readonly DiagramTestServices diagrams = new();

        [TearDown]
        public void DisposeDiagramServices() => this.diagrams.Dispose();

        [Test]
        public void VerifyAcceptanceReactsToPlacementAndRemovalWithinEachDiagram()
        {
            using var context = new ContextAwareService();
            var empty = new DiagramProjection([], []);
            using var first = this.diagrams.CreateViewModel(empty, context);
            using var second = this.diagrams.CreateViewModel(empty, context);
            using var session = new DragSession();
            using var firstZone = new DiagramDropZoneViewModel(session, first);
            using var secondZone = new DiagramDropZoneViewModel(session, second);
            firstZone.SetNativeAvailability(true);
            secondZone.SetNativeAvailability(true);
            var payload = new ElementDragPayload(new PartUsage());
            session.Begin(payload);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstZone.AcceptsCurrent, Is.True);
                Assert.That(secondZone.AcceptsCurrent, Is.True);
                Assert.That(firstZone.CurrentDropHint, Is.Null);
                Assert.That(secondZone.CurrentDropHint, Is.Null);
            }

            var placed = first.AddElement(payload.Element, 10, 20);
            Assert.That(placed.IsAccepted, Is.True);
            var rejectedByTarget = first.Accept(payload, new DiagramPoint(30, 40));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejectedByTarget.IsAccepted, Is.False);
                Assert.That(rejectedByTarget.OccurrenceId, Is.EqualTo(Guid.Empty));
                Assert.That(first.CanAccept(payload), Is.False);
                Assert.That(firstZone.AcceptsCurrent, Is.False);
                Assert.That(firstZone.PreviewSize, Is.Null);
                Assert.That(firstZone.CurrentDropHint, Is.EqualTo("This element is already present in this diagram."));
                Assert.That(secondZone.AcceptsCurrent, Is.True);
                Assert.That(secondZone.CurrentDropHint, Is.Null);
                Assert.That(second.Projection, Is.SameAs(empty));
            }

            var rejected = firstZone.Drop(payload, new DiagramPoint(30, 40));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected, Is.Null);
                Assert.That(session.Current, Is.Null);
                Assert.That(first.Projection.Nodes, Has.Length.EqualTo(1));
                Assert.That(firstZone.CurrentDropHint, Is.Null);
            }

            session.Begin(payload);
            first.UpdateProjection(empty);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(firstZone.AcceptsCurrent, Is.True);
                Assert.That(firstZone.CurrentDropHint, Is.Null);
            }
            var accepted = secondZone.Drop(payload, new DiagramPoint(50, 60));
            Assert.That(accepted, Is.Not.Null);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(accepted.IsAccepted, Is.True);
                Assert.That(second.Projection.Nodes[0].Occurrence.Element, Is.SameAs(payload.Element));
                Assert.That(first.Projection, Is.SameAs(empty));
            }
        }

        [Test]
        public void VerifyDuplicateHintTracksPayloadAndEditingPolicy()
        {
            using var context = new ContextAwareService();
            var element = new PartUsage { ElementId = "represented" };
            var projection = DiagramTestFactory.Create([element]);
            using var owner = this.diagrams.CreateViewModel(projection, context);
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            zone.SetNativeAvailability(true);
            var duplicate = new ElementDragPayload(element);
            session.Begin(duplicate);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Is.EqualTo("This element is already present in this diagram."));
                Assert.That(zone.PreviewSize, Is.Null);
                Assert.That(owner.GetElementDropRejectionReason(null), Is.Null);
            }

            session.Begin(new ElementDragPayload(new PartUsage { Id = element.Id, ElementId = element.ElementId }));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.True);
                Assert.That(zone.CurrentDropHint, Is.Null);
                Assert.That(zone.PreviewSize, Is.Not.Null);
            }

            session.Begin(duplicate);
            owner.Tools.Temporary = owner.Tools.Navigation;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Does.Contain("Pan mode"));
            }

            owner.Tools.Temporary = null;
            Assert.That(zone.CurrentDropHint, Is.EqualTo("This element is already present in this diagram."));
            owner.IsReadOnly = true;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Is.Null);
            }

            owner.IsReadOnly = false;
            Assert.That(zone.CurrentDropHint, Is.EqualTo("This element is already present in this diagram."));
            context.LifecycleState = ProjectLifecycleKind.Archived;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.CurrentDropHint, Is.Null);
                Assert.That(owner.Projection, Is.SameAs(projection));
            }
        }

        [Test]
        public void VerifyConstructedOwnerDropsExactCanonicalOccurrencesAndRejectsLiveRestrictions()
        {
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context);
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.Target, Is.SameAs(owner));
                Assert.That(zone.AcceptsCurrent, Is.False);
            }
            zone.SetNativeAvailability(true);
            var element = new PartUsage();
            var payload = new ElementDragPayload(element);
            session.Begin(payload);
            DiagramPlacementResult first = zone.Drop(payload, new DiagramPoint(30.125, 40.25));
            var occurrence = owner.Projection.Nodes[0].Occurrence;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsAccepted, Is.True);
                Assert.That(first.OccurrenceId, Is.EqualTo(occurrence.Id));
                Assert.That(occurrence.Element, Is.SameAs(element));
                Assert.That(session.Current, Is.Null);
                Assert.That(zone.PreviewSize, Is.Null);
            }

            var repeated = payload with { };
            session.Begin(repeated);
            var second = zone.Drop(repeated, new DiagramPoint(60, 70));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(second, Is.Null);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(1));
                Assert.That(owner.Projection.Nodes[0].Occurrence, Is.SameAs(occurrence));
                Assert.That(session.Current, Is.Null);
                Assert.That(zone.PreviewSize, Is.Null);
            }

            session.Begin(payload);
            owner.IsReadOnly = true;
            var rejected = zone.Drop(payload, new DiagramPoint(90, 100));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(rejected, Is.Null);
                Assert.That(session.Current, Is.Null);
                Assert.That(owner.Projection.Nodes, Has.Length.EqualTo(1));
            }
        }

        [TestCase("accepted")]
        [TestCase("rejected")]
        [TestCase("capability")]
        [TestCase("native")]
        [TestCase("disposed")]
        [TestCase("exception")]
        [TestCase("policy-exception")]
        public void VerifyDropRevalidatesAndCompletesItsCapturedOperationOnce(string outcome)
        {
            var payload = new ElementDragPayload(new PartUsage());
            var session = new Mock<IDragSession>(MockBehavior.Strict);
            session.SetupGet(value => value.Current).Returns(payload);
            session.Setup(value => value.End(payload)).Returns(true);
            var target = new Mock<IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(MockBehavior.Strict);
            var permitted = true;
            var policyThrows = false;
            target.Setup(value => value.CanAccept(payload)).Returns(() => policyThrows ? throw new InvalidOperationException("placement failed") : permitted);
            var location = new DiagramPoint(10, 20);
            var expected = new DiagramPlacementResult(outcome != "rejected", outcome == "rejected" ? Guid.Empty : Guid.NewGuid());

            if (outcome == "exception")
            {
                target.Setup(value => value.Accept(payload, location)).Throws(new InvalidOperationException("placement failed"));
            }
            else
            {
                target.Setup(value => value.Accept(payload, location)).Returns(expected);
            }

            using var zone = new DropZoneViewModel<ElementDragPayload, DiagramPoint, DiagramPlacementResult,
                IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(session.Object, target.Object);
            zone.SetNativeAvailability(true);
            Assert.That(zone.AcceptsCurrent, Is.True);

            switch (outcome)
            {
                case "capability":
                    permitted = false;
                    break;
                case "native":
                    zone.SetNativeAvailability(false);
                    break;
                case "disposed":
                    zone.Dispose();
                    break;
                case "policy-exception":
                    policyThrows = true;
                    break;
            }

            if (outcome is "exception" or "policy-exception")
            {
                Assert.That(() => zone.Drop(payload, location), Throws.InvalidOperationException.With.Message.EqualTo("placement failed"));
            }
            else
            {
                var result = zone.Drop(payload, location);
                Assert.That(result, outcome is "capability" or "native" or "disposed" ? Is.Null : Is.SameAs(expected));
            }

            session.Verify(value => value.End(payload), Times.Once);
            target.Verify(value => value.Accept(payload, location), outcome is "capability" or "native" or "disposed" or "policy-exception" ? Times.Never : Times.Once);
        }

        [Test]
        public void VerifyStaleDropCannotExecuteOrCompleteANewerEqualOperation()
        {
            using var session = new DragSession();
            var payload = new ElementDragPayload(new PartUsage());
            var newer = payload with { };
            var target = new Mock<IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(MockBehavior.Strict);
            target.Setup(value => value.CanAccept(It.IsAny<ElementDragPayload>())).Returns(true);
            using var zone = new DropZoneViewModel<ElementDragPayload, DiagramPoint, DiagramPlacementResult,
                IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(session, target.Object);
            zone.SetNativeAvailability(true);
            session.Begin(payload);
            session.Begin(newer);
            var result = zone.Drop(payload, new DiagramPoint(1, 2));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Null);
                Assert.That(session.Current, Is.SameAs(newer));
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Never);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VerifyReentrantDisposalDuringExecutionOrCompletionInvalidatesTheResult(bool duringCompletion)
        {
            using var session = new DragSession();
            var payload = new ElementDragPayload(new PartUsage());
            var target = new Mock<IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(MockBehavior.Strict);
            target.Setup(value => value.CanAccept(payload)).Returns(true);
            using var zone = new DropZoneViewModel<ElementDragPayload, DiagramPoint, DiagramPlacementResult,
                IDropTarget<ElementDragPayload, DiagramPoint, DiagramPlacementResult>>(session, target.Object);
            var location = new DiagramPoint(10, 20);
            target.Setup(value => value.Accept(payload, location)).Returns(() =>
            {
                if (!duringCompletion)
                {
                    zone.Dispose();
                }

                return new DiagramPlacementResult(true, Guid.NewGuid());
            });
            zone.SetNativeAvailability(true);
            session.Begin(payload);
            session.PropertyChanged += (_, _) =>
            {
                if (duringCompletion && session.Current is null)
                {
                    zone.Dispose();
                }
            };

            var result = zone.Drop(payload, location);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Null);
                Assert.That(session.Current, Is.Null);
                Assert.That(zone.AcceptsCurrent, Is.False);
                target.Verify(value => value.Accept(payload, location), Times.Once);
            }
        }

        [Test]
        public void VerifyPresentationIsCoherentAndIgnoresEquivalentSessionChanges()
        {
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context);
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            zone.SetNativeAvailability(true);
            var snapshots = new List<(bool Accepted, string Hint, DiagramSize Preview)>();
            zone.PropertyChanged += (_, _) => snapshots.Add((zone.AcceptsCurrent, zone.CurrentDropHint, zone.PreviewSize));
            var first = new ElementDragPayload(new PartUsage());
            var second = first with { };
            session.Begin(first);
            var afterStart = snapshots.Count;
            session.Begin(second);
            var obsoleteEnded = session.End(first);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.True);
                Assert.That(zone.PreviewSize, Is.EqualTo(new DiagramSize(240, 160)));
                Assert.That(snapshots, Has.Count.EqualTo(afterStart));
                Assert.That(obsoleteEnded, Is.False);
                Assert.That(session.Current, Is.SameAs(second));
            }

            owner.SetViewport(10.25, -20.5, 0.5);
            Assert.That(zone.PreviewSize, Is.EqualTo(new DiagramSize(120, 80)));
            zone.SetNativeAvailability(false);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.PreviewSize, Is.Null);
            }

            zone.SetNativeAvailability(true);
            session.End(second);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.PreviewSize, Is.Null);
                Assert.That(snapshots, Has.All.Matches<(bool Accepted, string Hint, DiagramSize Preview)>(value => value.Accepted == (value.Preview is not null)
                    && (!value.Accepted || value.Hint is null)));
            }
        }

        [Test]
        public void VerifyToolRejectionReasonChangesWhileAcceptanceRemainsFalse()
        {
            var blocked = new DiagramToolDefinition("inspect-only", "Inspect", "search") { AllowsElementDrop = false };
            var catalogue = DiagramTestServices.CreateCatalogue(blocked);
            var layout = new DiagramToolLayout([new(DiagramToolDefaults.Move), new(blocked.Id), new(DiagramToolDefaults.Pan)],
                DiagramToolDefaults.Move, DiagramToolDefaults.Pan);
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context, catalogue, layout);
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            zone.SetNativeAvailability(true);
            session.Begin(new ElementDragPayload(new PartUsage()));
            var active = owner.Tools.Active;
            owner.Tools.Temporary = owner.Tools.Navigation;
            var navigationHint = zone.CurrentDropHint;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Tools.Active, Is.SameAs(active));
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(navigationHint, Does.Contain("Pan mode"));
            }

            owner.Tools.Temporary = null;
            var selected = owner.Tools.TryActivate(blocked.Id);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(selected, Is.True);
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Is.EqualTo(owner.ElementDropRejectionReason).And.Not.EqualTo(navigationHint));
                Assert.That(zone.PreviewSize, Is.Null);
            }

            owner.IsReadOnly = true;
            Assert.That(zone.CurrentDropHint, Is.Null);
            context.LifecycleState = ProjectLifecycleKind.Archived;
            owner.IsReadOnly = false;
            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.CanAddElements, Is.False);
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Is.Null);
            }
        }

        [Test]
        public void VerifyReadOnlyTargetsDoNotPublishRawSessionChanges()
        {
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context);
            owner.IsReadOnly = true;
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            zone.SetNativeAvailability(true);
            var changes = 0;
            zone.PropertyChanged += (_, _) => changes++;
            var first = new ElementDragPayload(new PartUsage());
            var second = first with { };
            session.Begin(first);
            session.Begin(second);
            session.End(second);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(changes, Is.Zero);
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.CurrentDropHint, Is.Null);
                Assert.That(zone.PreviewSize, Is.Null);
            }
        }

        [Test]
        public void VerifyRegisteredFactoryOwnsIndependentMountsAndRequiresCircuitSession()
        {
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context);
            using var provider = new ServiceCollection().AddApplicationServices().BuildServiceProvider();
            using var scope = provider.CreateScope();
            var factory = scope.ServiceProvider.GetRequiredService<Func<IDiagramViewModel, DiagramDropZoneViewModel>>();
            var session = scope.ServiceProvider.GetRequiredService<IDragSession>();
            using var second = factory(owner);
            second.SetNativeAvailability(true);
            var payload = new ElementDragPayload(new PartUsage());
            DiagramDropZoneViewModel first;

            using (first = factory(owner))
            {
                first.SetNativeAvailability(true);
                session.Begin(payload);
            }
            var changes = 0;
            first.PropertyChanged += (_, _) => changes++;
            owner.SetViewport(5, 6, 0.5);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first, Is.Not.SameAs(second));
                Assert.That(first.AcceptsCurrent, Is.False);
                Assert.That(second.AcceptsCurrent, Is.True);
                Assert.That(second.PreviewSize, Is.EqualTo(new DiagramSize(120, 80)));
                Assert.That(changes, Is.Zero);
                Assert.That(session.Current, Is.SameAs(payload));
            }

            using var missing = new ServiceCollection().AddApplicationServices().RemoveAll<IDragSession>().BuildServiceProvider();
            using var missingScope = missing.CreateScope();
            var invalidFactory = missingScope.ServiceProvider.GetRequiredService<Func<IDiagramViewModel, DiagramDropZoneViewModel>>();
            Assert.That(() => invalidFactory(owner), Throws.InvalidOperationException);
        }
    }
}
