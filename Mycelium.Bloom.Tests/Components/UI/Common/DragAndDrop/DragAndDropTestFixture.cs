// ------------------------------------------------------------------------------------------------
// <copyright file="DragAndDropTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Common.DragAndDrop
{
    using System;
    using System.ComponentModel;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Rendering;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Components.UI.Common.DragAndDrop;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.DragAndDrop;

    using SysML2.NET.Core.POCO.Systems.Parts;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class DragAndDropTestFixture : BunitContext
    {
        private IDragSession Session => this.Services.GetRequiredService<IDragSession>();

        public DragAndDropTestFixture()
        {
            this.Services.AddApplicationServices();
        }

        [Test]
        public void VerifySessionPreservesCanonicalReferenceAndDistinctEqualPayloadLifetimes()
        {
            var element = new PartUsage();
            var first = new ElementDragPayload(element);
            var second = first with { };
            this.Session.Begin(first);
            this.Session.Begin(second);
            Assert.That(this.Session.Current, Is.SameAs(second).And.Property(nameof(ElementDragPayload.Element)).SameAs(element));

            var completed = this.Session.End(first);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(completed, Is.False);
                Assert.That(this.Session.Current, Is.SameAs(second));
            }

            var endedCurrent = this.Session.End(second);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(endedCurrent, Is.True);
                Assert.That(this.Session.Current, Is.Null);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyRepeatedSourceOperationsPreservePayloadTypeAndBorrowedReferences(bool usesElementPayload)
        {
            var element = new PartUsage();
            DragPayload payload = usesElementPayload ? new ElementDragPayload(element) : new OtherPayload("panel");
            var source = this.RenderSource(payload);
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            var first = this.Session.Current;
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            var second = this.Session.Current;
            var endedObsolete = this.Session.End(first);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first, Is.EqualTo(payload).And.Not.SameAs(payload));
                Assert.That(second, Is.EqualTo(payload).And.Not.SameAs(payload).And.Not.SameAs(first));
                Assert.That(first, Is.TypeOf(payload.GetType()));
                Assert.That(second, Is.TypeOf(payload.GetType()));
                Assert.That(endedObsolete, Is.False);
                Assert.That(this.Session.Current, Is.SameAs(second));
            }

            if (usesElementPayload)
            {
                Assert.That(((ElementDragPayload)second).Element, Is.SameAs(element));
            }

            await source.Find("button").TriggerEventAsync("ondragend", new DragEventArgs());
            Assert.That(this.Session.Current, Is.Null);
        }

        [Test]
        public void VerifyProductionRegistrationIsRequiredAndCircuitScoped()
        {
            using var provider = new ServiceCollection().AddApplicationServices().BuildServiceProvider();
            using var firstScope = provider.CreateScope();
            var secondScope = provider.CreateScope();
            var first = firstScope.ServiceProvider.GetRequiredService<IDragSession>();
            var second = secondScope.ServiceProvider.GetRequiredService<IDragSession>();
            var payload = new ElementDragPayload(new PartUsage());
            second.Begin(payload);
            secondScope.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first, Is.Not.SameAs(second));
                Assert.That(first.Current, Is.Null);
                Assert.That(second.Current, Is.Null);
                Assert.That(() => second.Begin(payload), Throws.TypeOf<ObjectDisposedException>());
            }

            using var missing = new BunitContext();
            Assert.That(() => missing.Render<DragSource>(parameters => parameters
                .Add(source => source.Payload, payload).Add(source => source.Draggable, true).Add(source => source.ChildContent, SourceMarkup)),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public async Task VerifyOlderSourceEndAndDisposalDoNotClearNewerDrag()
        {
            var firstElement = new PartUsage();
            var first = this.RenderSource(new ElementDragPayload(firstElement));
            var secondElement = new PartUsage { Id = firstElement.Id };
            var second = this.RenderSource(new ElementDragPayload(secondElement));
            await first.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            await second.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            var current = this.Session.Current;
            await first.Find("button").TriggerEventAsync("ondragend", new DragEventArgs());
            first.Instance.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Session.Current, Is.SameAs(current));
                Assert.That(((ElementDragPayload)this.Session.Current).Element, Is.SameAs(secondElement));
                Assert.That(second.Markup.TrimStart(), Does.StartWith("<button"));
            }

            await second.Find("button").TriggerEventAsync("ondragend", new DragEventArgs());
            Assert.That(this.Session.Current, Is.Null);
        }

        [Test]
        public async Task VerifyDisablingReplacingAndDisposingSourceReleaseItsPayload()
        {
            var first = new ElementDragPayload(new PartUsage());
            var source = this.RenderSource(first);
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            source.Render(parameters => parameters.Add(value => value.Draggable, false));
            Assert.That(this.Session.Current, Is.Null);
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            Assert.That(this.Session.Current, Is.Null);

            source.Render(parameters => parameters.Add(value => value.Draggable, true));
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            var replacement = new ElementDragPayload(new PartUsage { Id = first.Element.Id });
            source.Render(parameters => parameters.Add(value => value.Payload, replacement));
            Assert.That(this.Session.Current, Is.Null);
            await source.Find("button").TriggerEventAsync("ondragstart", new DragEventArgs());
            Assert.That(((ElementDragPayload)this.Session.Current).Element, Is.SameAs(replacement.Element));
            await this.DisposeComponentsAsync();
            Assert.That(this.Session.Current, Is.Null);
        }

        [Test]
        public async Task VerifyRejectedZonesDoNotRenderForSessionChanges()
        {
            var accepted = this.RenderZone(CreateTarget(() => true).Object);
            var rejected = this.RenderZone(CreateTarget(() => false).Object);
            var initial = rejected.Instance.Rendered;
            var payload = new ElementDragPayload(new PartUsage());
            await accepted.InvokeAsync(() => this.Session.Begin(payload));
            var afterStart = rejected.Instance.Rendered;
            await accepted.InvokeAsync(() => this.Session.End(payload));
            var afterEnd = rejected.Instance.Rendered;

            Assert.That(new[] { initial, afterStart, afterEnd }, Is.EqualTo(new[] { initial, initial, initial }));
        }

        [Test]
        public void VerifyCallerCannotShareTheMountOwnedViewModel()
        {
            var target = CreateTarget(() => true);
            using var supplied = new TestDropZoneViewModel(this.Session, target.Object);
            supplied.SetNativeAvailability(true);

            Assert.That(() => this.Render<TestDropZone>(parameters => parameters.Add(value => value.Target, target.Object)
                .Add(value => value.ViewModel, supplied)), Throws.InvalidOperationException);

            this.Session.Begin(new ElementDragPayload(new PartUsage()));
            Assert.That(supplied.AcceptsCurrent, Is.True);
        }

        [Test]
        public async Task VerifyAcceptanceFollowsSessionAndReactiveTargetWithoutDragoverCallbacks()
        {
            var permitted = true;
            var target = CreateTarget(() => permitted);
            var zone = this.RenderZone(target.Object);
            Assert.That(zone.Find("output").TextContent, Is.EqualTo("False"));
            var payload = new ElementDragPayload(new PartUsage());
            await zone.InvokeAsync(() => this.Session.Begin(payload));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("True")));
            permitted = false;
            await zone.InvokeAsync(() => target.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("Capability")));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("False")));
            permitted = true;
            await zone.InvokeAsync(() => target.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("Capability")));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("True")));
            await zone.InvokeAsync(() => this.Session.End(payload));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("False")));
        }

        [Test]
        public async Task VerifyBackgroundSessionNotificationsUseTheRendererDispatcher()
        {
            var target = CreateTarget(() => true);
            var zone = this.RenderZone(target.Object);
            var payload = new ElementDragPayload(new PartUsage());
            await Task.Run(() => this.Session.Begin(payload));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("True")));
            await Task.Run(() => this.Session.End(payload));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("False")));
        }

        [Test]
        public async Task VerifyExternalAndDifferentTypedPayloadsAreRejected()
        {
            var target = CreateTarget(() => true);
            var zone = this.RenderZone(target.Object);
            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));
            var other = new OtherPayload("panel");
            await zone.InvokeAsync(() => this.Session.Begin(other));
            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.Instance.AcceptsCurrent, Is.False);
                Assert.That(this.Session.Current, Is.SameAs(other));
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifySuccessfulDropUsesCanonicalPayloadAndNativeReleaseCoordinates()
        {
            var payload = new ElementDragPayload(new PartUsage());
            var target = CreateTarget(() => true);
            var result = new DropResult(true);
            target.Setup(value => value.Accept(payload, new DiagramPoint(123.328125, -45.666))).Returns(result);
            DropResult received = null;
            var zone = this.Render<TestDropZone>(parameters => parameters.Add(value => value.Target, target.Object)
                .Add(value => value.DropAccepted, (DropResult accepted) => received = accepted));
            await zone.InvokeAsync(() => this.Session.Begin(payload));
            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs { ClientX = 123.328125, ClientY = -45.666 }));

            using (Assert.EnterMultipleScope())
            {
                target.Verify(value => value.Accept(payload, new DiagramPoint(123.328125, -45.666)), Times.Once);
                Assert.That(this.Session.Current, Is.Null);
                Assert.That(received, Is.SameAs(result));
            }
        }

        [Test]
        public async Task VerifyLateDropCannotClearNewerEqualPayload()
        {
            var payload = new ElementDragPayload(new PartUsage());
            var newer = payload with { };
            var target = CreateTarget(() => true);
            var zone = this.RenderZone(target.Object);
            zone.Instance.Location = new TaskCompletionSource<DiagramPoint>(TaskCreationOptions.RunContinuationsAsynchronously);
            await zone.InvokeAsync(() => this.Session.Begin(payload));
            var drop = zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Instance.LocationRequests, Is.EqualTo(1)));
            await zone.InvokeAsync(() => this.Session.Begin(newer));
            zone.Instance.Location.SetResult(new DiagramPoint(10, 20));
            await drop;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Session.Current, Is.SameAs(newer));
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Never);
            }
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task VerifyFailedNativeResolutionCompletesOnlyItsCapturedOperation(bool cancel, bool replacePayload)
        {
            var payload = new ElementDragPayload(new PartUsage());
            var newer = payload with { };
            var target = CreateTarget(() => true);
            var zone = this.RenderZone(target.Object);
            zone.Instance.Location = new TaskCompletionSource<DiagramPoint>(TaskCreationOptions.RunContinuationsAsynchronously);
            await zone.InvokeAsync(() => this.Session.Begin(payload));
            var drop = zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Instance.LocationRequests, Is.EqualTo(1)));

            if (replacePayload)
            {
                await zone.InvokeAsync(() => this.Session.Begin(newer));
            }

            if (cancel)
            {
                zone.Instance.Location.SetCanceled();
                await Assert.ThatAsync(() => drop, Throws.InstanceOf<OperationCanceledException>());
            }
            else
            {
                zone.Instance.Location.SetException(new InvalidOperationException("location failed"));
                await Assert.ThatAsync(() => drop, Throws.InvalidOperationException.With.Message.EqualTo("location failed"));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Session.Current, replacePayload ? Is.SameAs(newer) : Is.Null);
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Never);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyNativeBoundaryHandsOffCleanupExactlyOnce(bool failResolution)
        {
            var payload = new ElementDragPayload(new PartUsage());
            DragPayload current = payload;
            var session = new Mock<IDragSession>(MockBehavior.Strict);
            session.SetupGet(value => value.Current).Returns(() => current);
            session.Setup(value => value.End(payload)).Callback(() => current = null).Returns(true);
            this.Services.AddSingleton(session.Object);
            var target = CreateTarget(() => true);
            target.Setup(value => value.Accept(payload, It.IsAny<DiagramPoint>())).Returns(new DropResult(true));
            var zone = this.RenderZone(target.Object);

            if (failResolution)
            {
                zone.Instance.Location = new TaskCompletionSource<DiagramPoint>(TaskCreationOptions.RunContinuationsAsynchronously);
                zone.Instance.Location.SetException(new InvalidOperationException("location failed"));
                await Assert.ThatAsync(() => zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs())), Throws.InvalidOperationException);
            }
            else
            {
                await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));
            }

            using (Assert.EnterMultipleScope())
            {
                session.Verify(value => value.End(payload), Times.Once);
                target.Verify(value => value.Accept(payload, It.IsAny<DiagramPoint>()), failResolution ? Times.Never : Times.Once);
                Assert.That(session.Object.Current, Is.Null);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyDropFeedbackRequiresSuccessfulTargetAcceptance(bool accepted)
        {
            var target = CreateTarget(() => true);
            target.Setup(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>())).Returns(new DropResult(accepted));
            var feedback = 0;
            var zone = this.Render<TestDropZone>(parameters => parameters.Add(value => value.Target, target.Object)
                .Add(value => value.DropAccepted, (DropResult result) => feedback++));
            await zone.InvokeAsync(() => this.Session.Begin(new ElementDragPayload(new PartUsage())));
            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(feedback, Is.EqualTo(accepted ? 1 : 0));
                Assert.That(this.Session.Current, Is.Null);
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyUnexpectedFeedbackFailureRemainsObservableAndEndsTheSession()
        {
            var target = CreateTarget(() => true);
            target.Setup(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>())).Returns(new DropResult(true));
            var zone = this.Render<TestDropZone>(parameters => parameters.Add(value => value.Target, target.Object)
                .Add(value => value.DropAccepted, (DropResult result) => throw new InvalidOperationException("feedback failed")));
            await zone.InvokeAsync(() => this.Session.Begin(new ElementDragPayload(new PartUsage())));
            await Assert.ThatAsync(() => zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs())),
                Throws.InvalidOperationException.With.Message.EqualTo("feedback failed"));
            Assert.That(this.Session.Current, Is.Null);
        }

        [TestCase("capability")]
        [TestCase("replacement")]
        [TestCase("disposal")]
        public async Task VerifyPendingDropRevalidatesTargetAndLifetime(string change)
        {
            var permitted = true;
            var target = CreateTarget(() => permitted);
            var zone = this.RenderZone(target.Object);
            zone.Instance.Location = new TaskCompletionSource<DiagramPoint>(TaskCreationOptions.RunContinuationsAsynchronously);
            await zone.InvokeAsync(() => this.Session.Begin(new ElementDragPayload(new PartUsage())));
            var drop = zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Instance.LocationRequests, Is.EqualTo(1)));
            var completion = zone.Instance.Location;

            if (change == "capability")
            {
                permitted = false;
            }
            else if (change == "replacement")
            {
                zone.Render(parameters => parameters.Add(value => value.Target, CreateTarget(() => true).Object));
            }
            else
            {
                await this.DisposeComponentsAsync();
            }

            completion.SetResult(new DiagramPoint(10, 20));
            await drop;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.Session.Current, Is.Null);
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Never);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyAcceptedOperationCannotNotifyAReplacedOrDisposedMount(bool replace)
        {
            var target = CreateTarget(() => true);
            IRenderedComponent<TestDropZone> zone = null;
            var feedback = 0;
            target.Setup(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>())).Returns(() =>
            {
                if (replace)
                {
                    zone.Render(parameters => parameters.Add(value => value.Target, CreateTarget(() => true).Object));
                }
                else
                {
                    zone.Instance.Dispose();
                }

                return new DropResult(true);
            });
            zone = this.Render<TestDropZone>(parameters => parameters.Add(value => value.Target, target.Object)
                .Add(value => value.DropAccepted, (DropResult result) => feedback++));
            await zone.InvokeAsync(() => this.Session.Begin(new ElementDragPayload(new PartUsage())));
            await zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs()));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(feedback, Is.Zero);
                Assert.That(this.Session.Current, Is.Null);
                target.Verify(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>()), Times.Once);
            }
        }

        [Test]
        public async Task VerifyUnexpectedApplicationFailureRemainsObservableAndReleasesSession()
        {
            var target = CreateTarget(() => true);
            target.Setup(value => value.Accept(It.IsAny<ElementDragPayload>(), It.IsAny<DiagramPoint>())).Throws(new InvalidOperationException("projection failed"));
            var zone = this.RenderZone(target.Object);
            await zone.InvokeAsync(() => this.Session.Begin(new ElementDragPayload(new PartUsage())));
            await Assert.ThatAsync(() => zone.InvokeAsync(() => zone.Instance.DropAsync(new DragEventArgs())),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo("projection failed"));

            Assert.That(this.Session.Current, Is.Null);
        }

        [Test]
        public async Task VerifyReplacedAndDisposedTargetsNoLongerDriveRendering()
        {
            var first = CreateTarget(() => false);
            var secondPermitted = false;
            var second = CreateTarget(() => secondPermitted);
            var zone = this.RenderZone(first.Object);
            var payload = new ElementDragPayload(new PartUsage());
            await zone.InvokeAsync(() => this.Session.Begin(payload));
            zone.Render(parameters => parameters.Add(value => value.Target, second.Object));
            var rendered = zone.Instance.Rendered;
            secondPermitted = true;
            await zone.InvokeAsync(() => first.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("Capability")));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(zone.Instance.Rendered, Is.EqualTo(rendered));
                Assert.That(zone.Find("output").TextContent, Is.EqualTo("False"));
            }

            await zone.InvokeAsync(() => second.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("Capability")));
            await zone.WaitForAssertionAsync(() => Assert.That(zone.Find("output").TextContent, Is.EqualTo("True")));
            var instance = zone.Instance;
            await this.DisposeComponentsAsync();
            rendered = instance.Rendered;
            this.Session.End(payload);
            second.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("Capability"));
            Assert.That(instance.Rendered, Is.EqualTo(rendered));
        }

        private IRenderedComponent<DragSource> RenderSource(DragPayload payload) => this.Render<DragSource>(parameters =>
            parameters.Add(source => source.Payload, payload).Add(source => source.Draggable, true).Add(source => source.ChildContent, SourceMarkup));

        private IRenderedComponent<TestDropZone> RenderZone(IDropTarget<ElementDragPayload, DiagramPoint, DropResult> target) =>
            this.Render<TestDropZone>(parameters => parameters.Add(zone => zone.Target, target));

        private static Mock<IDropTarget<ElementDragPayload, DiagramPoint, DropResult>> CreateTarget(Func<bool> permitted)
        {
            var target = new Mock<IDropTarget<ElementDragPayload, DiagramPoint, DropResult>>(MockBehavior.Strict);
            target.Setup(value => value.CanAccept(It.IsAny<ElementDragPayload>())).Returns(() => permitted());
            return target;
        }

        private static RenderFragment SourceMarkup(DragSource source) => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "draggable", source.Draggable ? "true" : "false");
            builder.AddAttribute(2, "ondragstart", EventCallback.Factory.Create<DragEventArgs>(source, source.Start));
            builder.AddAttribute(3, "ondragend", EventCallback.Factory.Create<DragEventArgs>(source, source.End));
            builder.CloseElement();
        };

        private sealed record OtherPayload(string Value) : DragPayload;

        public sealed class TestDropZone :
            DropZoneBase<ElementDragPayload, DiagramPoint, DropResult, IDropTarget<ElementDragPayload, DiagramPoint, DropResult>, TestDropZoneViewModel>
        {
            [Inject]
            private IDragSession Session { get; set; }

            [Parameter]
            public EventCallback<DropResult> DropAccepted { get; set; }

            protected override TestDropZoneViewModel CreateViewModel(IDropTarget<ElementDragPayload, DiagramPoint, DropResult> target) => new(this.Session, target);

            public TaskCompletionSource<DiagramPoint> Location { get; set; }

            public int LocationRequests { get; private set; }

            public int Rendered { get; private set; }

            protected override Task NotifyAcceptedAsync(DropResult result) => this.DropAccepted.InvokeAsync(result);

            protected override ValueTask<DiagramPoint> ResolveLocation(DragEventArgs args)
            {
                this.LocationRequests++;
                return this.Location is null ? ValueTask.FromResult(new DiagramPoint(args.ClientX, args.ClientY)) : new ValueTask<DiagramPoint>(this.Location.Task);
            }

            protected override void BuildRenderTree(RenderTreeBuilder builder)
            {
                this.Rendered++;
                builder.OpenElement(0, "output");
                builder.AddContent(1, this.AcceptsCurrent.ToString());
                builder.CloseElement();
            }
        }

        public sealed class TestDropZoneViewModel : DropZoneViewModel<ElementDragPayload, DiagramPoint, DropResult, IDropTarget<ElementDragPayload, DiagramPoint, DropResult>>
        {
            public TestDropZoneViewModel(IDragSession session, IDropTarget<ElementDragPayload, DiagramPoint, DropResult> target) : base(session, target)
            {

            }


        }
    }
}
