// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceShellTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.UI.Organisms.WorkspaceShell
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Bunit;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Testing;
    using Microsoft.JSInterop;
    using Microsoft.JSInterop.Infrastructure;

    using Moq;

    using Mycelium.Bloom.Tests.Common;

    using WorkspaceShellComponent = Mycelium.Bloom.Components.UI.Organisms.WorkspaceShell.WorkspaceShell;

    /// <summary>
    /// Tests the <see cref="WorkspaceShellComponent" /> component.
    /// </summary>
    [TestFixture]
    public sealed class WorkspaceShellTestFixture
    {
        private BunitContext context;
        private FakeLogger<WorkspaceShellComponent> logger;

        [SetUp]
        public void SetUp()
        {
            this.context = new BunitContext();
            this.logger = new FakeLogger<WorkspaceShellComponent>();
            this.context.Services.AddSingleton<ILogger<WorkspaceShellComponent>>(this.logger);
        }

        [TearDown]
        public async Task TearDown()
        {
            await this.context.DisposeAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyDisposalCancelsPendingImportAndReleasesALateModule(bool cancelled)
        {
            var import = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            var module = new Mock<IJSObjectReference>(MockBehavior.Strict);
            module.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            var (shell, token) = this.RenderShell(import.Task);
            var cancellation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = token.Register(cancellation.SetResult);

            var disposal = shell.Instance.DisposeAsync();
            await cancellation.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(disposal.IsCompleted, Is.False);

            if (cancelled)
            {
                import.SetCanceled(token);
            }
            else
            {
                import.SetResult(module.Object);
            }

            await disposal;
            await shell.Instance.DisposeAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(token.IsCancellationRequested, Is.True);
                Assert.That(this.logger.Collector.GetSnapshot().Any(record => record.Level >= LogLevel.Warning), Is.False);
                module.Verify(js => js.InvokeAsync<IJSObjectReference>("create", It.IsAny<object[]>()), Times.Never);
                module.Verify(js => js.DisposeAsync(), cancelled ? Times.Never() : Times.Once());
            }
        }

        [TestCase("timeout", LogLevel.Warning)]
        [TestCase("disconnect", LogLevel.Debug)]
        [TestCase("unexpected", LogLevel.Warning)]
        public async Task VerifyImportFailureIsReportedWithoutLosingTheShell(string reason, LogLevel level)
        {
            Exception failure = reason switch
            {
                "disconnect" => new JSDisconnectedException("Disconnected"),
                "timeout" => new TaskCanceledException(),
                _ => new JSException("Import failed")
            };

            var (shell, _) = this.RenderShell(Task.FromException<IJSObjectReference>(failure));
            shell.Render(parameters => parameters.Add(value => value.RightPanelWidth, 450));
            var separator = shell.Find("[role='separator']");
            await shell.Instance.DisposeAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(separator.GetAttribute("aria-valuenow"), Is.EqualTo("450"));
                Assert.That(this.logger.Collector.Count, Is.EqualTo(1));
                Assert.That(this.logger.LatestRecord.Level, Is.EqualTo(level));
                Assert.That(this.logger.LatestRecord.Exception, Is.SameAs(failure));
            }
        }

        [TestCase("create")]
        [TestCase("dispose")]
        [TestCase("late")]
        public async Task VerifyTeardownReleasesTheCallbackAndLateInteractionEvenAfterBrowserFailure(string operation)
        {
            var pending = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            var module = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var interaction = new Mock<IJSObjectReference>(MockBehavior.Strict);
            var failure = new JSException("Interaction failed");
            DotNetObjectReference<WorkspaceShellComponent> callback = null;
            module.Setup(js => js.InvokeAsync<IJSObjectReference>("create", It.IsAny<object[]>()))
                .Callback<string, object[]>((_, args) => callback = (DotNetObjectReference<WorkspaceShellComponent>)args[1])
                .Returns(new ValueTask<IJSObjectReference>(pending.Task));
            module.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            interaction.Setup(js => js.DisposeAsync()).Returns(ValueTask.CompletedTask);
            var detach = interaction.Setup(js => js.InvokeAsync<IJSVoidResult>("dispose", It.IsAny<CancellationToken>(), It.IsAny<object[]>()));

            if (operation == "dispose")
            {
                detach.ThrowsAsync(failure);
            }
            else
            {
                detach.ReturnsAsync((IJSVoidResult)null);
            }

            var (shell, _) = this.RenderShell(Task.FromResult(module.Object));
            var disposal = shell.Instance.DisposeAsync();
            Assert.That(disposal.IsCompleted, Is.False);

            if (operation == "create")
            {
                pending.SetException(failure);
            }
            else
            {
                pending.SetResult(interaction.Object);
            }

            await disposal;
            var expected = operation == "create" ? Times.Never() : Times.Once();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => callback.Value, Throws.TypeOf<ObjectDisposedException>());
                Assert.That(this.logger.Collector.Count, Is.EqualTo(operation == "late" ? 0 : 1));
                interaction.Verify(js => js.InvokeAsync<IJSVoidResult>("update", It.IsAny<object[]>()), Times.Never);
                interaction.Verify(js => js.InvokeAsync<IJSVoidResult>("dispose", It.Is<CancellationToken>(token => token.CanBeCanceled && !token.IsCancellationRequested),
                    It.IsAny<object[]>()), expected);
                interaction.Verify(js => js.DisposeAsync(), expected);
                module.Verify(js => js.DisposeAsync(), Times.Once);
            }
        }

        [TestCase(double.NaN, 260, 600, 320, "rightPanelWidth")]
        [TestCase(double.PositiveInfinity, 260, 600, 320, "rightPanelWidth")]
        [TestCase(380, double.NaN, 600, 320, "rightPanelMinimumWidth")]
        [TestCase(380, double.PositiveInfinity, 600, 320, "rightPanelMinimumWidth")]
        [TestCase(380, 0, 600, 320, "rightPanelMinimumWidth")]
        [TestCase(380, -1, 600, 320, "rightPanelMinimumWidth")]
        [TestCase(380, 260, double.NaN, 320, "rightPanelMaximumWidth")]
        [TestCase(380, 260, double.PositiveInfinity, 320, "rightPanelMaximumWidth")]
        [TestCase(380, 260, 259, 320, "rightPanelMaximumWidth")]
        [TestCase(380, 260, 600, double.NaN, "minimumMainContentWidth")]
        [TestCase(380, 260, 600, double.PositiveInfinity, "minimumMainContentWidth")]
        [TestCase(380, 260, 600, -1, "minimumMainContentWidth")]
        public void VerifyInvalidResizeConfigurationIdentifiesItsArgument(
            double width, double minimum, double maximum, double centerMinimum, string argument)
        {
            Assert.That(() => this.context.Render<WorkspaceShellComponent>(parameters => parameters
                    .Add(shell => shell.MainContent, "<span>Canvas</span>")
                    .Add(shell => shell.RightPanelResizable, true)
                    .Add(shell => shell.RightPanelWidth, width)
                    .Add(shell => shell.RightPanelMinimumWidth, minimum)
                    .Add(shell => shell.RightPanelMaximumWidth, maximum)
                    .Add(shell => shell.MinimumMainContentWidth, centerMinimum)),
                Throws.TypeOf<ArgumentOutOfRangeException>()
                    .With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo(argument));
        }

        [Test]
        public void VerifyResizeValidationRemainsOptIn()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanelWidth, double.NaN)
                .Add(shell => shell.RightPanelMinimumWidth, -1));

            Assert.That(component.FindAll("[role='separator']"), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyDisposalRemainsIdempotentWhenTheCircuitDisconnects(bool disconnected)
        {
            var module = this.context.JSInterop.SetupModule("./Components/UI/Organisms/WorkspaceShell/WorkspaceShell.razor.js");
            var interaction = module.SetupModule("create", _ => true);
            interaction.Mode = JSRuntimeMode.Loose;
            var disposal = interaction.SetupVoid("dispose");
            if (disconnected)
            {
                disposal.SetException(new JSDisconnectedException("Circuit disconnected"));
            }
            else
            {
                disposal.SetVoidResult();
            }
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanel, "<span>Properties</span>")
                .Add(shell => shell.RightPanelResizable, true));

            await component.Instance.DisposeAsync();
            await component.Instance.DisposeAsync();

            Assert.That(disposal.Invocations, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task VerifyControlledCollapseRetainsContentAndCompactReveal()
        {
            this.context.JSInterop.Mode = JSRuntimeMode.Loose;
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanel, "<input aria-label='Panel input' />")
                .Add(shell => shell.RightPanelWidth, 460)
                .Add(shell => shell.RightPanelCollapsed, true));
            var panel = component.Find(".mb-workspace-shell__right-panel");
            using (Assert.EnterMultipleScope())
            {
                Assert.That(panel.HasAttribute("hidden"), Is.True);
                Assert.That(panel.HasAttribute("inert"), Is.True);
                Assert.That(component.FindAll("input"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll("[role='separator']"), Is.Empty);
            }
            component.Render(parameters => parameters.Add(shell => shell.RightPanelCollapsed, false));
            await component.InvokeAsync(component.Instance.RevealRightPanel);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.Find(".mb-workspace-shell__right-panel").GetAttribute("data-narrow-active"), Is.EqualTo("true"));
                Assert.That(component.Instance.RightPanelWidth, Is.EqualTo(460));
            }

            await component.InvokeAsync(component.Instance.RevealMainContent);
            Assert.That(component.Find(".mb-workspace-shell__main").GetAttribute("data-narrow-active"), Is.EqualTo("true"));

            await component.InvokeAsync(component.Instance.RevealRightPanel);
            component.Render(parameters => parameters.Add(shell => shell.RightPanelCollapsed, true));
            Assert.That(component.Find(".mb-workspace-shell__main").GetAttribute("data-narrow-active"), Is.EqualTo("true"));
            component.Render(parameters => parameters.Add(shell => shell.RightPanelVisible, false));
            Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Is.Empty);
        }

        [Test]
        public async Task VerifyResizeOptInPublishesBoundedWidthWithoutMutatingParameters()
        {
            this.context.JSInterop.Mode = JSRuntimeMode.Loose;
            double? requested = null;
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanel, "<span>Inspector</span>")
                .Add(shell => shell.RightPanelWidthChanged, width => requested = width));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll("[role='separator']"), Is.Empty);
                Assert.That(this.context.JSInterop.Invocations, Is.Empty);
            }
            component.Render(parameters => parameters.Add(shell => shell.RightPanelResizable, true));
            var separator = component.Find("[role='separator']");
            using (Assert.EnterMultipleScope())
            {
                Assert.That(separator.GetAttribute("aria-orientation"), Is.EqualTo("vertical"));
                Assert.That(separator.GetAttribute("aria-controls"), Is.EqualTo(component.Find("aside").Id));
                Assert.That(separator.GetAttribute("aria-valuemin"), Is.EqualTo("260"));
                Assert.That(separator.GetAttribute("aria-valuemax"), Is.EqualTo("600"));
            }
            await component.InvokeAsync(() => component.Instance.CommitRightPanelWidth(900));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(requested, Is.EqualTo(600));
                Assert.That(component.Instance.RightPanelWidth, Is.EqualTo(380));
            }
            await component.InvokeAsync(() => component.Instance.CommitRightPanelWidth(200));
            Assert.That(requested, Is.EqualTo(260));
            component.Render(parameters => parameters.Add(shell => shell.RightPanelCollapsed, true));
            await component.InvokeAsync(() => component.Instance.CommitRightPanelWidth(450));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(requested, Is.EqualTo(260));
                Assert.That(component.FindAll("[role='separator']"), Is.Empty);
            }

            component.Render(parameters => parameters.Add(shell => shell.RightPanelCollapsed, false));
            await component.Instance.DisposeAsync();
            await component.InvokeAsync(() => component.Instance.CommitRightPanelWidth(450));

            Assert.That(requested, Is.EqualTo(260));
        }

        /// <summary>
        /// Verifies all workspace regions render with semantic structure and accessible labels.
        /// </summary>
        [Test]
        public void VerifyAllRegionsRenderSemanticStructure()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(component => component.Header, "<span>Header</span>")
                .Add(component => component.LeftPanel, "<span>Left</span>")
                .Add(component => component.MainContent, "<span>Main</span>")
                .Add(component => component.RightPanel, "<span>Right</span>")
                .Add(component => component.StatusBar, "<span>Status</span>")
                .Add(component => component.OverlayContent, "<button>Overlay</button>")
                .Add(component => component.AriaLabel, "Architecture workspace")
                .Add(component => component.HeaderAriaLabel, "Architecture header")
                .Add(component => component.LeftPanelAriaLabel, "Model navigation")
                .Add(component => component.MainContentAriaLabel, "Diagram canvas")
                .Add(component => component.RightPanelAriaLabel, "Element inspector")
                .Add(component => component.StatusBarAriaLabel, "Diagram status"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.Find("section.mb-workspace-shell").GetAttribute("aria-label"),
                    Is.EqualTo("Architecture workspace"));
                Assert.That(component.Find(".mb-workspace-shell__header").GetAttribute("aria-label"),
                    Is.EqualTo("Architecture header"));
                Assert.That(component.Find("aside.mb-workspace-shell__left-panel").GetAttribute("aria-label"),
                    Is.EqualTo("Model navigation"));
                Assert.That(component.Find("div.mb-workspace-shell__main").GetAttribute("role"),
                    Is.EqualTo("region"));
                Assert.That(component.Find("div.mb-workspace-shell__main").GetAttribute("aria-label"),
                    Is.EqualTo("Diagram canvas"));
                Assert.That(component.FindAll("main"), Is.Empty);
                Assert.That(component.Find("aside.mb-workspace-shell__right-panel").GetAttribute("aria-label"),
                    Is.EqualTo("Element inspector"));
                Assert.That(component.Find(".mb-workspace-shell__status").GetAttribute("aria-label"),
                    Is.EqualTo("Diagram status"));
                Assert.That(component.Find(".mb-workspace-shell__overlay").TextContent.Trim(), Is.EqualTo("Overlay"));
                Assert.That(component.FindAll(".mb-workspace-shell__pane-button"), Has.Count.EqualTo(3));
            }
        }

        /// <summary>
        /// Verifies compact pane controls expose one active region without removing the other region content.
        /// </summary>
        [Test]
        public async Task VerifyNarrowPaneControlsRemainIndependent()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.LeftPanel, "<span>Navigation</span>")
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanel, "<span>Details</span>")
                .Add(shell => shell.CompactLeftPanelLabel, "Navigation")
                .Add(shell => shell.CompactMainContentLabel, "Editors")
                .Add(shell => shell.CompactRightPanelLabel, "Auxiliary"));
            var paneButtons = component.FindAll(".mb-workspace-shell__pane-button");

            foreach (var paneButton in paneButtons)
            {
                var controlledRegionId = paneButton.GetAttribute("aria-controls");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(controlledRegionId, Is.Not.Empty);
                    Assert.That(component.FindAll($"#{controlledRegionId}"), Has.Count.EqualTo(1));
                }
            }

            await paneButtons.Single(button => button.TextContent.Trim() == "Navigation").ClickAsync();
            paneButtons = component.FindAll(".mb-workspace-shell__pane-button");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(paneButtons.Single(button => button.TextContent.Trim() == "Navigation")
                    .GetAttribute("aria-pressed"), Is.EqualTo("true"));
                Assert.That(component.Find(".mb-workspace-shell__left-panel")
                    .GetAttribute("data-narrow-active"), Is.EqualTo("true"));
            }

            await paneButtons.Single(button => button.TextContent.Trim() == "Editors").ClickAsync();
            paneButtons = component.FindAll(".mb-workspace-shell__pane-button");

            Assert.That(paneButtons.Single(button => button.TextContent.Trim() == "Editors")
                .GetAttribute("aria-pressed"), Is.EqualTo("true"));

            await paneButtons.Single(button => button.TextContent.Trim() == "Auxiliary").ClickAsync();
            paneButtons = component.FindAll(".mb-workspace-shell__pane-button");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(paneButtons.Single(button => button.TextContent.Trim() == "Auxiliary")
                    .GetAttribute("aria-pressed"), Is.EqualTo("true"));
                Assert.That(component.Find(".mb-workspace-shell__right-panel")
                    .GetAttribute("data-narrow-active"), Is.EqualTo("true"));
                Assert.That(component.Find(".mb-workspace-shell__main")
                    .GetAttribute("data-narrow-active"), Is.EqualTo("false"));
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__main"), Has.Count.EqualTo(1));
            }
        }

        /// <summary>
        /// Verifies removing the active optional pane restores the compact view to the main content.
        /// </summary>
        [Test]
        public void VerifyRemovingActiveOptionalPaneSelectsMainContent()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.LeftPanel, "<span>Navigation</span>")
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.RightPanel, "<span>Details</span>"));

            component.FindAll(".mb-workspace-shell__pane-button")
                .Single(button => button.TextContent.Trim() == "Navigation")
                .Click();
            component.Render(parameters => parameters.Add(shell => shell.LeftPanelVisible, false));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__pane-button")
                    .Single(button => button.TextContent.Trim() == "Canvas")
                    .GetAttribute("aria-pressed"), Is.EqualTo("true"));
            }

            component.FindAll(".mb-workspace-shell__pane-button")
                .Single(button => button.TextContent.Trim() == "Details")
                .Click();
            component.Render(parameters => parameters.Add(shell => shell.RightPanelVisible, false));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__pane-button"), Is.Empty);
                Assert.That(component.Find(".mb-workspace-shell__main")
                    .GetAttribute("data-narrow-active"), Is.EqualTo("true"));
            }
        }

        /// <summary>
        /// Verifies visibility parameters add and remove optional panels while preserving main content.
        /// </summary>
        [Test]
        public void VerifyPanelVisibilityChangesApply()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(component => component.LeftPanel, "<span>Left</span>")
                .Add(component => component.MainContent, "<span>Main remains</span>")
                .Add(component => component.RightPanel, "<span>Right</span>")
                .Add(component => component.LeftPanelVisible, false)
                .Add(component => component.RightPanelVisible, false));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Is.Empty);
                Assert.That(component.Find(".mb-workspace-shell__main").TextContent, Does.Contain("Main remains"));
            }

            component.Render(parameters => parameters
                .Add(component => component.LeftPanelVisible, true)
                .Add(component => component.RightPanelVisible, true));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Has.Count.EqualTo(1));
                Assert.That(component.Find(".mb-workspace-shell__main").TextContent, Does.Contain("Main remains"));
            }
        }

        /// <summary>
        /// Verifies collapsed navigation state changes the shell width contract without hiding its content.
        /// </summary>
        [Test]
        public void VerifyLeftPanelCollapseStateAndCustomAttributesApply()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.LeftPanel, "<span>Navigation remains</span>")
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.LeftPanelCollapsed, true)
                .Add(shell => shell.Class, "custom-shell")
                .AddUnmatched("data-testid", "workspace-shell"));
            var root = component.Find("section.mb-workspace-shell");
            var leftPanel = component.Find("aside.mb-workspace-shell__left-panel");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(root.ClassList, Does.Contain("mb-workspace-shell--left-panel-collapsed"));
                Assert.That(root.ClassList, Does.Contain("custom-shell"));
                Assert.That(root.GetAttribute("data-testid"), Is.EqualTo("workspace-shell"));
                Assert.That(root.GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));
                Assert.That(leftPanel.GetAttribute("data-collapsed"), Is.EqualTo("true"));
                Assert.That(leftPanel.TextContent, Does.Contain("Navigation remains"));
            }

            component.Render(parameters => parameters.Add(shell => shell.LeftPanelCollapsed, false));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.Find("section.mb-workspace-shell").ClassList,
                    Does.Not.Contain("mb-workspace-shell--left-panel-collapsed"));
                Assert.That(component.Find("section.mb-workspace-shell")
                    .GetAttribute("data-navigation-collapsed"), Is.EqualTo("false"));
                Assert.That(component.Find("aside.mb-workspace-shell__left-panel")
                    .GetAttribute("data-collapsed"), Is.EqualTo("false"));
            }
        }

        /// <summary>
        /// Verifies controlled collapse state overrides a conflicting unmatched semantic attribute.
        /// </summary>
        [Test]
        public void VerifyControlledCollapseStateOverridesConflictingUnmatchedAttribute()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.MainContent, "<span>Canvas</span>")
                .Add(shell => shell.LeftPanelCollapsed, true)
                .AddUnmatched("data-navigation-collapsed", "false"));

            Assert.That(component.Find("section.mb-workspace-shell")
                .GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));
        }

        /// <summary>
        /// Verifies the full-application presentation remains explicit and preserves every optional shell region.
        /// </summary>
        [Test]
        public void VerifyFullApplicationPresentationStateApplies()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(shell => shell.Header, "<span>Header</span>")
                .Add(shell => shell.LeftPanel, "<span>Navigation</span>")
                .Add(shell => shell.MainContent, "<span>Editor</span>")
                .Add(shell => shell.RightPanel, "<span>Auxiliary</span>")
                .Add(shell => shell.StatusBar, "<span>Status</span>")
                .Add(shell => shell.FullApplication, true)
                .Add(shell => shell.LeftPanelCollapsed, true)
                .Add(shell => shell.Class, "application-shell")
                .AddUnmatched("data-testid", "application-workspace"));
            var root = component.Find("section.mb-workspace-shell");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(root.ClassList, Does.Contain("mb-workspace-shell--full-application"));
                Assert.That(root.ClassList, Does.Contain("mb-workspace-shell--left-panel-collapsed"));
                Assert.That(root.ClassList, Does.Contain("application-shell"));
                Assert.That(root.GetAttribute("data-testid"), Is.EqualTo("application-workspace"));
                Assert.That(root.GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));
                Assert.That(component.FindAll(".mb-workspace-shell__header"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__main"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__status"), Has.Count.EqualTo(1));
            }

            component.Render(parameters => parameters
                .Add(shell => shell.FullApplication, false)
                .Add(shell => shell.LeftPanelCollapsed, false));
            root = component.Find("section.mb-workspace-shell");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(root.ClassList, Does.Not.Contain("mb-workspace-shell--full-application"));
                Assert.That(root.ClassList, Does.Not.Contain("mb-workspace-shell--left-panel-collapsed"));
                Assert.That(root.GetAttribute("data-navigation-collapsed"), Is.EqualTo("false"));
                Assert.That(component.FindAll(".mb-workspace-shell__left-panel"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel"), Has.Count.EqualTo(1));
            }
        }

        /// <summary>
        /// Verifies embedded and full-application styles retain their distinct size and overflow contracts.
        /// </summary>
        [Test]
        public void VerifyPresentationStyleContracts()
        {
            var style = File.ReadAllText(Path.Combine(
                TestRepository.GetRootPath(),
                "Mycelium.Bloom",
                "Components",
                "UI",
                "Organisms",
                "WorkspaceShell",
                "WorkspaceShell.razor.css"));
            var embeddedRule = GetStyleRule(style, ".mb-workspace-shell");
            var fullApplicationRule = GetStyleRule(style, ".mb-workspace-shell--full-application");
            var collapsedRule = GetStyleRule(
                style,
                ".mb-workspace-shell--left-panel-collapsed .mb-workspace-shell__body");
            var fullApplicationRegionsRule = GetStyleRule(
                style,
                ".mb-workspace-shell--full-application .mb-workspace-shell__header,");
            var fullApplicationLeftPanelRule = GetStyleRule(
                style,
                ".mb-workspace-shell--full-application .mb-workspace-shell__left-panel {");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(embeddedRule, Does.Contain("--workspace-shell-left-panel-collapsed-width: 3.5rem;"));
                Assert.That(embeddedRule, Does.Contain("min-width: 0;"));
                Assert.That(embeddedRule, Does.Contain("min-height: 0;"));
                Assert.That(embeddedRule, Does.Contain("overflow: hidden;"));
                Assert.That(embeddedRule, Does.Contain("border: var(--border-width-default) solid var(--border-subtle);"));
                Assert.That(fullApplicationRule, Does.Contain("--workspace-shell-left-panel-collapsed-width: var(--spacing-52);"));
                Assert.That(fullApplicationRule, Does.Contain("margin: 0;"));
                Assert.That(fullApplicationRule, Does.Contain("padding: 0;"));
                Assert.That(fullApplicationRule, Does.Contain("border: 0;"));
                Assert.That(fullApplicationRule, Does.Contain("border-radius: 0;"));
                Assert.That(collapsedRule,
                    Does.Contain("--workspace-shell-left-panel-width: var(--workspace-shell-left-panel-collapsed-width);"));
                Assert.That(fullApplicationRegionsRule, Does.Contain("overflow: hidden;"));
                Assert.That(fullApplicationLeftPanelRule, Does.Contain("position: relative;"));
                Assert.That(fullApplicationLeftPanelRule, Does.Contain("z-index: 7;"));
                Assert.That(fullApplicationLeftPanelRule, Does.Contain("overflow: visible;"));
                Assert.That(style, Does.Match(
                    @"(?s)@supports\s*\(interpolate-size:\s*allow-keywords\)\s*\{\s*\.mb-workspace-shell__left-panel\s*\{[^}]*interpolate-size:\s*allow-keywords;"));
                Assert.That(style, Does.Contain("@media (prefers-reduced-motion: reduce)"));
            }
        }

        /// <summary>
        /// Verifies absent optional fragments leave no empty regions or grid items.
        /// </summary>
        [Test]
        public void VerifyAbsentOptionalRegionsAreOmitted()
        {
            var component = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(component => component.MainContent, "<span>Main only</span>"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindAll(".mb-workspace-shell__header"), Is.Empty);
                Assert.That(component.FindAll("aside"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__status"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__overlay"), Is.Empty);
                Assert.That(component.FindAll(".mb-workspace-shell__pane-switcher"), Is.Empty);
                Assert.That(component.Find(".mb-workspace-shell__main").TextContent.Trim(), Is.EqualTo("Main only"));
            }
        }

        /// <summary>
        /// Verifies separate shell instances retain independent panel visibility.
        /// </summary>
        [Test]
        public void VerifyInstancesRemainIndependent()
        {
            var hiddenPanels = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(component => component.MainContent, "<span>First</span>")
                .Add(component => component.LeftPanel, "<span>First left</span>")
                .Add(component => component.LeftPanelVisible, false));
            var visiblePanels = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(component => component.MainContent, "<span>Second</span>")
                .Add(component => component.LeftPanel, "<span>Second left</span>"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(hiddenPanels.FindAll("aside"), Is.Empty);
                Assert.That(visiblePanels.FindAll("aside"), Has.Count.EqualTo(1));
                Assert.That(hiddenPanels.Find(".mb-workspace-shell__main").TextContent, Does.Contain("First"));
                Assert.That(visiblePanels.Find(".mb-workspace-shell__main").TextContent, Does.Contain("Second"));
            }
        }

        /// <summary>
        /// Extracts a CSS declaration block for contract-level style assertions.
        /// </summary>
        /// <param name="style">The complete scoped stylesheet.</param>
        /// <param name="selector">The selector whose first declaration block should be returned.</param>
        /// <returns>The declaration block without its braces.</returns>
        private static string GetStyleRule(string style, string selector)
        {
            var selectorIndex = style.IndexOf(selector, StringComparison.Ordinal);
            Assert.That(selectorIndex, Is.GreaterThanOrEqualTo(0), $"Could not find CSS selector '{selector}'.");

            var openingBraceIndex = style.IndexOf('{', selectorIndex);
            Assert.That(openingBraceIndex, Is.GreaterThan(selectorIndex));

            var closingBraceIndex = style.IndexOf('}', openingBraceIndex);
            Assert.That(closingBraceIndex, Is.GreaterThan(openingBraceIndex));

            return style.Substring(openingBraceIndex + 1, closingBraceIndex - openingBraceIndex - 1);
        }

        private (IRenderedComponent<WorkspaceShellComponent> Shell, CancellationToken Token) RenderShell(Task<IJSObjectReference> import)
        {
            var token = CancellationToken.None;
            var runtime = new Mock<IJSRuntime>(MockBehavior.Strict);
            runtime.Setup(js => js.InvokeAsync<IJSObjectReference>("import", It.IsAny<CancellationToken>(), It.IsAny<object[]>()))
                .Callback<string, CancellationToken, object[]>((_, cancellation, _) => token = cancellation)
                .Returns(new ValueTask<IJSObjectReference>(import));
            this.context.Services.AddSingleton(runtime.Object);

            var shell = this.context.Render<WorkspaceShellComponent>(parameters => parameters
                .Add(value => value.MainContent, "<span>Canvas</span>")
                .Add(value => value.RightPanel, "<span>Properties</span>")
                .Add(value => value.RightPanelResizable, true));

            return (shell, token);
        }
    }
}
