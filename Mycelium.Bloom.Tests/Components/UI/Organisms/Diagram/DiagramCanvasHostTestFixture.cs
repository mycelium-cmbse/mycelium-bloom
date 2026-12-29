// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramCanvasHostTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.Diagram
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

    using Blazor.Diagrams;
    using Blazor.Diagrams.Core.Geometry;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Testing;
    using Microsoft.JSInterop;
    using Microsoft.JSInterop.Infrastructure;

    using Moq;

    using Mycelium.Bloom.Components.UI.Organisms.Diagram;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;

    using SysML2.NET.Core.POCO.Systems.Parts;

    [TestFixture]
    public sealed class DiagramCanvasHostTestFixture
    {
        private BunitContext context;
        private FakeLogger<DiagramCanvasHost> logger;
        private DiagramTestServices diagrams;

        [SetUp]
        public void SetUp()
        {
            this.diagrams = new DiagramTestServices();
            this.context = new BunitContext();
            this.logger = new FakeLogger<DiagramCanvasHost>();
            this.context.Services.AddSingleton<ILogger<DiagramCanvasHost>>(this.logger);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
            this.diagrams.Dispose();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyDisposalOwnsLateBrowserReferencesWithoutStartingAnotherRegistration(bool attaching)
        {
            var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            var module = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var handle = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var registration = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            module.Setup(js => js.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", It.IsAny<object[]>())).Returns(new ValueTask<IJSObjectReference>(registration.Task));
            module.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            handle.Setup(js => js.InvokeAsync<IJSVoidResult>("dispose", It.IsAny<object[]>())).ReturnsAsync((IJSVoidResult)null);
            handle.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);

            if (attaching)
            {
                import.SetResult(module.Object);
            }

            var canvas = this.RenderHost(import.Task);

            if (attaching)
            {
                module.Verify(js => js.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", It.IsAny<object[]>()), Times.Once);
            }

            var disposal = canvas.Instance.DisposeAsync();
            Assert.That(disposal.IsCompleted, Is.False);

            if (!attaching)
            {
                import.SetResult(module.Object);
            }

            registration.SetResult(handle.Object);
            await disposal;
            await canvas.Instance.DisposeAsync();
            var expected = attaching ? Times.Once() : Times.Never();

            using (Assert.EnterMultipleScope())
            {
                module.Verify(js => js.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", It.IsAny<object[]>()), expected);
                handle.Verify(js => js.InvokeAsync<IJSVoidResult>("dispose", It.IsAny<object[]>()), expected);
                handle.Verify(js => js.DisposeAsync(), expected);
                module.Verify(js => js.DisposeAsync(), Times.Once);
                Assert.That(this.logger.Collector.Count, Is.Zero);
            }
        }

        [TestCase(true, LogLevel.Debug)]
        [TestCase(false, LogLevel.Warning)]
        public async Task VerifyCancelledImportOnlyDegradesToDebugDuringDisposal(bool disposing, LogLevel level)
        {
            var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            var canvas = this.RenderHost(import.Task);
            var measurement = canvas.Instance.MeasureFocusAsync();
            var disposal = disposing ? canvas.Instance.DisposeAsync() : ValueTask.CompletedTask;

            import.SetCanceled();
            await disposal;
            var result = await measurement;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result, Is.Null);
                Assert.That(this.logger.LatestRecord.Level, Is.EqualTo(level));
                Assert.That(this.logger.LatestRecord.Exception, Is.InstanceOf<OperationCanceledException>());
            }
        }

        [TestCase("import", LogLevel.Warning)]
        [TestCase("attach", LogLevel.Warning)]
        [TestCase("disconnect", LogLevel.Debug)]
        [TestCase("cleanup", LogLevel.Warning)]
        [TestCase("cancel", LogLevel.Debug)]
        public async Task VerifyInterruptedInteractionsAreLoggedAndBrowserResourcesReleased(string operation, LogLevel level)
        {
            Exception failure = operation switch
            {
                "disconnect" => new JSDisconnectedException("Disconnected"),
                "cancel" => new TaskCanceledException(),
                "import" => new TimeoutException(),
                _ => new JSException("Browser failure")
            };

            var module = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var handle = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var registration = module.Setup(js => js.InvokeAsync<IJSObjectReference>("attachDiagramPointerCapture", It.IsAny<object[]>()));

            if (operation is "attach" or "disconnect")
            {
                registration.ThrowsAsync(failure);
            }
            else
            {
                registration.ReturnsAsync(handle.Object);
            }

            module.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            handle.Setup(js => js.InvokeAsync<IJSVoidResult>("dispose", It.IsAny<object[]>())).ThrowsAsync(failure);
            handle.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            handle.Setup(js => js.InvokeAsync<bool>("hasFocus", It.IsAny<object[]>())).ReturnsAsync(true);
            var import = operation == "import" ? Task.FromException<IJSObjectReference>(failure) : Task.FromResult(module.Object);

            var canvas = this.RenderHost(import);
            var focused = await canvas.Instance.HasFocusAsync();
            await canvas.Instance.DisposeAsync();
            var focusedAfterDisposal = await canvas.Instance.HasFocusAsync();
            await canvas.Instance.ReleasePointerCaptureAsync();
            var hasHandle = operation is "cleanup" or "cancel";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(focused, Is.EqualTo(hasHandle));
                Assert.That(focusedAfterDisposal, Is.False);
                Assert.That(this.logger.Collector.Count, Is.EqualTo(1));
                Assert.That(this.logger.LatestRecord.Level, Is.EqualTo(level));
                Assert.That(this.logger.LatestRecord.Exception, Is.SameAs(failure));
                handle.Verify(js => js.DisposeAsync(), hasHandle ? Times.Once() : Times.Never());
                module.Verify(js => js.DisposeAsync(), operation == "import" ? Times.Never() : Times.Once());
            }
        }

        [Test]
        public async Task VerifyDescendantRowRetainsItsCascadedPointerForSpaceActivation()
        {
            this.ConfigureDiagram();
            this.context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            this.context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 1000, 700));
            using var selection = new ContextAwareService();
            using var owner = this.diagrams.CreateViewModel(GeneralViewExample.Create(DiagramTestFactory.CreateProjector()), selection);
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var row = component.FindComponents<DiagramCompartmentRow>().Single(value => value.Instance.ViewModel.Element.ElementId == "example-attribute");
            var pointer = component.FindComponent<CascadingValue<IDiagramPointerBehavior>>().Instance.Value;
            Assert.That(selection.SelectedElement, Is.Null);

            await row.Find("button").KeyDownAsync(new KeyboardEventArgs { Key = " ", Code = "Space" });
            await component.InvokeAsync(() =>
            {
                pointer.KeyChanged(" ", "Space", true);
                pointer.KeyChanged(" ", "Space", false);
            });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(selection.SelectedElement, Is.SameAs(row.Instance.ViewModel.Element));
                Assert.That(owner.Tools.Effective, Is.SameAs(owner.Tools.Active));
                Assert.That(pointer.IsInteracting, Is.False);
            }
        }

        [Test]
        public async Task VerifyRendererDisposalReleasesNativeResourcesDuringPendingInitialization()
        {
            this.ConfigureDiagram();
            this.context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            var bounds = this.context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true);
            var element = new PartUsage();
            using var owner = this.diagrams.CreateViewModel(DiagramTestFactory.Create([element]), new ContextAwareService());
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var native = component.FindComponent<CascadingValue<BlazorDiagram>>().Instance.Value;
            Assert.That(native.Nodes, Has.Count.EqualTo(1));

            var disposal = this.context.DisposeAsync().AsTask();
            Assert.That(disposal.IsCompleted, Is.False);
            bounds.SetResult(new Rectangle(0, 0, 1000, 700));
            await disposal;
            var viewport = owner.Viewport;
            native.SetZoom(1.5);
            owner.Select(element);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(native.Nodes, Is.Empty);
                Assert.That(native.Links, Is.Empty);
                Assert.That(owner.Viewport, Is.SameAs(viewport));
                Assert.That(owner.Projection.Nodes[0].Occurrence.Element, Is.SameAs(element));
                Assert.That(owner.GetNodeViewModel(owner.Projection.Nodes[0].Occurrence.Id).IsSelected, Is.True);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyDisposeDuringScriptLoadingSkipsNativeInitialization(bool disconnected)
        {
            this.ConfigureDiagram();
            var module = this.context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
            var load = module.SetupVoid("ensureDiagramAssets");
            this.context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true).SetResult(new Rectangle(0, 0, 1000, 700));
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), new ContextAwareService());
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            Assert.That(component.FindComponents<DiagramCanvasHost>(), Is.Empty);
            await component.InvokeAsync(() => component.Render(parameters => parameters.Add(value => value.IsNested, true)));
            Assert.That(component.FindComponents<DiagramCanvasHost>(), Is.Empty);
            await this.context.Renderer.Dispatcher.InvokeAsync(component.Instance.Dispose);
            if (disconnected)
            {
                load.SetException(new JSDisconnectedException("The test circuit has disconnected."));
            }
            else
            {
                load.SetVoidResult();
            }
            await this.context.Renderer.Dispatcher.InvokeAsync(() => Task.CompletedTask);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.context.JSInterop.Invocations, Has.None.Property(nameof(JSRuntimeInvocation.Identifier)).EqualTo("ZBlazorDiagrams.getBoundingClientRect"));
                Assert.That(owner.Projection.Nodes, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyDisposeWaitsForPendingNativeBoundsInitialization()
        {
            this.ConfigureDiagram();
            this.context.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            var bounds = this.context.JSInterop.Setup<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true);
            using var owner = this.diagrams.CreateViewModel(new DiagramProjection([], []), new ContextAwareService());
            var component = this.context.Render<DiagramCanvas>(parameters => parameters.Add(value => value.ViewModel, owner));
            var canvas = component.FindComponent<DiagramCanvasHost>();

            var disposal = canvas.Instance.DisposeAsync().AsTask();
            Assert.That(disposal.IsCompleted, Is.False);
            bounds.SetResult(new Rectangle(0, 0, 1000, 700));
            await disposal;
            await canvas.Instance.DisposeAsync();

            Assert.That(owner.Projection.Nodes, Is.Empty);
        }

        private void ConfigureDiagram()
        {
            this.context.Services.AddApplicationServices();
            this.context.SetRendererInfo(new RendererInfo("Server", true));
            this.context.JSInterop.Mode = JSRuntimeMode.Loose;
        }

        private IRenderedComponent<DiagramCanvasHost> RenderHost(Task<IJSObjectReference> import)
        {
            var runtime = new Mock<IJSRuntime>();
            runtime.Setup(js => js.InvokeAsync<Rectangle>("ZBlazorDiagrams.getBoundingClientRect", It.IsAny<object[]>())).ReturnsAsync(new Rectangle(0, 0, 1000, 700));
            runtime.Setup(js => js.InvokeAsync<IJSObjectReference>("import", It.IsAny<object[]>())).Returns(new ValueTask<IJSObjectReference>(import));
            this.context.Services.AddSingleton(runtime.Object);

            var canvas = this.context.Render<DiagramCanvasHost>(parameters => parameters.AddCascadingValue(new BlazorDiagram()));
            runtime.Verify(js => js.InvokeAsync<IJSObjectReference>("import", It.IsAny<object[]>()), Times.Once);

            return canvas;
        }
    }
}
