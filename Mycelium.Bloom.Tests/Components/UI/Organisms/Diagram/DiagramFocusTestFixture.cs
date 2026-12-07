// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramFocusTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.Diagram
{
    using System.Threading.Tasks;

    using Blazor.Diagrams.Core.Geometry;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;

    using Mycelium.Bloom.Components.UI.Organisms.Diagram;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.Tests.Common;

    using SysML2.NET.Core.POCO.Systems.Parts;

    [TestFixture]
    public sealed class DiagramFocusTestFixture
    {
        private readonly DiagramTestServices diagrams = new();

        [TearDown]
        public void DisposeServices() => this.diagrams.Dispose();

        [TestCase(0.5, 800, 240, -340)]
        [TestCase(1.0, 800, 240, -340)]
        [TestCase(2.0, 800, 240, -340)]
        [TestCase(1.0, 80, 20, 20.25)]
        [TestCase(1.0, 150, 100, 0)]
        [TestCase(1.0, 600.25, 100, 0)]
        [TestCase(1.0, 600.75, 100, -0.75)]
        [TestCase(1.0, 0, 900, 0)]
        [TestCase(1.0, 400, 900, -299.75)]
        [TestCase(1.0, -600, 900, 400)]
        [TestCase(1.0, 800, 0, -100)]
        public void VerifyRevealFocusUsesMinimumNativePanAndRetainsPresentation(double zoom, double left, double width, double expected)
        {
            using var selection = new ContextAwareService();
            var element = new PartUsage();
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([element]), selection);
            owner.SetViewport(17.25, -8.5, zoom);
            owner.Select(element);
            owner.IsReadOnly = true;
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(100.25, 50.5, 599.75, 400));
            var projection = owner.Projection;
            var node = owner.GetNodeViewModel(projection.Nodes[0].Occurrence.Id);
            var position = node.Position;
            var size = node.Size;
            var active = owner.Tools.Active;

            renderer.RevealFocus(new DiagramFocusMeasurement(1, left, 490.5, width, 20, 100.25, 50.5, 599.75, 400, 599.75, 400));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Viewport.PanX, Is.EqualTo(17.25 + expected));
                Assert.That(owner.Viewport.PanY, Is.EqualTo(-68.5));
                Assert.That(owner.Viewport.Zoom, Is.EqualTo(zoom));
                Assert.That(renderer.Diagram.Pan.X, Is.EqualTo(owner.Viewport.PanX));
                Assert.That(renderer.Diagram.Pan.Y, Is.EqualTo(owner.Viewport.PanY));
                Assert.That(selection.SelectedElement, Is.SameAs(element));
                Assert.That(owner.Projection, Is.SameAs(projection));
                Assert.That(node.Position, Is.SameAs(position));
                Assert.That(node.Size, Is.SameAs(size));
                Assert.That(owner.Tools.Active, Is.SameAs(active));
            }
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(-1)]
        [TestCase(0)]
        public void VerifyInvalidFocusGeometryDoesNotChangeViewport(double canvasWidth)
        {
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            owner.SetViewport(15, 25, 1.5);
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 600, 400));
            var viewport = owner.Viewport;

            renderer.RevealFocus(new DiagramFocusMeasurement(1, 900, 700, 100, 50, 0, 0, canvasWidth, 400, 600, 400));

            Assert.That(owner.Viewport, Is.SameAs(viewport));
        }

        [TestCase(0.14441342807424595)]
        [TestCase(0.5)]
        [TestCase(2.0)]
        public void VerifyRevealFocusUsesNativeLocalPanInsideScaledAncestors(double scale)
        {
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            owner.SetViewport(0, 0, 1);
            owner.IsReadOnly = true;
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 600 * scale, 400 * scale));

            renderer.RevealFocus(new DiagramFocusMeasurement(1, 900 * scale, 700 * scale, 100 * scale, 50 * scale,
                0, 0, 600 * scale, 400 * scale, 600, 400));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Viewport.PanX, Is.EqualTo(-400).Within(0.000001));
                Assert.That(owner.Viewport.PanY, Is.EqualTo(-350).Within(0.000001));
                Assert.That(owner.Viewport.Zoom, Is.EqualTo(1));
            }
        }

        [Test]
        public void VerifyVisibleFocusAndActiveGestureDoNotMoveViewport()
        {
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            owner.SetViewport(15, 25, 1.5);
            using var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 600, 400));
            var viewport = owner.Viewport;
            renderer.RevealFocus(new DiagramFocusMeasurement(1, 100, 100, 100, 50, 0, 0, 600, 400, 600, 400));
            Assert.That(owner.Viewport, Is.SameAs(viewport));
            renderer.Pointer.KeyChanged(" ", "Space", true, false);
            renderer.RevealFocus(new DiagramFocusMeasurement(2, 900, 100, 100, 50, 0, 0, 600, 400, 600, 400));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(renderer.Pointer.IsInteracting, Is.True);
                Assert.That(owner.Viewport, Is.SameAs(viewport));
            }
        }

        [Test]
        public void VerifyFocusRevealIsIndependentAndRetainedAfterRemount()
        {
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            using var other = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            owner.SetViewport(0, 0, 1.5);
            using var otherRenderer = this.diagrams.CreateRenderer(other);
            var otherViewport = other.Viewport;
            var renderer = this.diagrams.CreateRenderer(owner);
            renderer.Diagram.SetContainer(new Rectangle(0, 0, 600, 400));
            renderer.RevealFocus(new DiagramFocusMeasurement(1, 900, 100, 100, 50, 0, 0, 600, 400, 600, 400));
            var retained = owner.Viewport;
            renderer.Dispose();
            renderer.RevealFocus(new DiagramFocusMeasurement(2, 2000, 100, 100, 50, 0, 0, 600, 400, 600, 400));
            using var remount = this.diagrams.CreateRenderer(owner);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(retained.PanX, Is.EqualTo(-400));
                Assert.That(owner.Viewport, Is.SameAs(retained));
                Assert.That(remount.Diagram.Pan.X, Is.EqualTo(-400));
                Assert.That(remount.Diagram.Zoom, Is.EqualTo(1.5));
                Assert.That(other.Viewport, Is.SameAs(otherViewport));
            }
        }

        [TestCase("current")]
        [TestCase("browser-stale")]
        [TestCase("viewport")]
        [TestCase("focus-out")]
        [TestCase("placement")]
        [TestCase("replacement")]
        [TestCase("disposal")]
        public async Task VerifyAsynchronousFocusMeasurementRejectsObsoleteOwnership(string transition)
        {
            await using var context = new BunitContext();
            context.Services.AddApplicationServices();
            context.SetRendererInfo(new RendererInfo("Server", true));
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var module = context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
            module.SetupVoid("ensureDiagramAssets").SetVoidResult();
            var handle = module.SetupModule("attachDiagramPointerCapture", _ => true);
            var measurement = handle.Setup<DiagramFocusMeasurement>("measureFocus", _ => true);
            handle.Setup<bool>("isFocusCurrent", _ => true).SetResult(transition != "browser-stale");
            context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 600, 400));
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            using var replacement = this.diagrams.CreateViewModel(DiagramTestFactory.Create([new PartUsage()]), new ContextAwareService());
            owner.SetViewport(0, 0, 1);
            var component = context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            await component.WaitForAssertionAsync(() => Assert.That(component.FindComponents<DiagramCanvasHost>(), Has.Count.EqualTo(1)));
            var pending = component.Find(".general-diagram-canvas").TriggerEventAsync("onfocusin", new FocusEventArgs());
            await component.WaitForAssertionAsync(() => Assert.That(handle.Invocations["measureFocus"], Has.Count.EqualTo(1)));

            switch (transition)
            {
                case "viewport":
                    await component.InvokeAsync(() => owner.SetViewport(12, 24, 1));
                    break;
                case "focus-out":
                    await component.Find(".general-diagram-canvas").TriggerEventAsync("onfocusout", new FocusEventArgs());
                    break;
                case "placement":
                    context.Services.GetRequiredService<IDragSession>().Begin(new ElementDragPayload(new PartUsage()));
                    break;
                case "replacement":
                    await component.InvokeAsync(() => component.Render(parameters => parameters.Add(value => value.ViewModel, replacement)));
                    break;
                case "disposal":
                    await context.Renderer.Dispatcher.InvokeAsync(component.Instance.Dispose);
                    break;
            }

            var before = owner.Viewport;
            measurement.SetResult(new DiagramFocusMeasurement(1, 900, 100, 100, 50, 0, 0, 600, 400, 600, 400));
            await pending;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(owner.Viewport.PanX, Is.EqualTo(transition == "current" ? -400 : before.PanX));
                Assert.That(owner.Viewport.PanY, Is.EqualTo(before.PanY));
                Assert.That(owner.Viewport.Zoom, Is.EqualTo(before.Zoom));
            }
        }
    }
}
