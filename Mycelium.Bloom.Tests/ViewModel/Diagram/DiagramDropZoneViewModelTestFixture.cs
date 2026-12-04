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

    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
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
        public void VerifyPresentationIsCoherentAndIgnoresEquivalentSessionChanges()
        {
            using var context = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), context);
            using var session = new DragSession();
            using var zone = new DiagramDropZoneViewModel(session, owner);
            zone.SetNativeAvailability(true);
            var snapshots = new List<(bool Accepted, string Hint, string Preview)>();
            zone.PropertyChanged += (_, _) => snapshots.Add((zone.AcceptsCurrent, zone.CurrentDropHint, zone.PreviewStyle));
            var first = new ElementDragPayload(new PartUsage());
            var second = first with { };
            session.Begin(first);
            var afterStart = snapshots.Count;
            session.Begin(second);
            var obsoleteEnded = session.End(first);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.True);
                Assert.That(zone.PreviewStyle, Is.EqualTo("width:240px;height:160px"));
                Assert.That(snapshots, Has.Count.EqualTo(afterStart));
                Assert.That(obsoleteEnded, Is.False);
                Assert.That(session.Current, Is.SameAs(second));
            }

            owner.SetViewport(10.25, -20.5, 0.5);
            Assert.That(zone.PreviewStyle, Is.EqualTo("width:120px;height:80px"));
            zone.SetNativeAvailability(false);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.PreviewStyle, Is.Null);
            }

            zone.SetNativeAvailability(true);
            session.End(second);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.AcceptsCurrent, Is.False);
                Assert.That(zone.PreviewStyle, Is.Null);
                Assert.That(snapshots, Has.All.Matches<(bool Accepted, string Hint, string Preview)>(value => value.Accepted == (value.Preview is not null)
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
                Assert.That(zone.PreviewStyle, Is.Null);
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
                Assert.That(zone.PreviewStyle, Is.Null);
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
                Assert.That(second.PreviewStyle, Is.EqualTo("width:120px;height:80px"));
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
