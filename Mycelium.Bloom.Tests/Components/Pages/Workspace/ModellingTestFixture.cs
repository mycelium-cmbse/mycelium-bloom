// ------------------------------------------------------------------------------------------------
// <copyright file="ModellingTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Components.Pages.Workspace
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Collections.ObjectModel;
    using System.ComponentModel;
    using System.IO;
    using System.Linq;
    using System.Reactive.Subjects;
    using System.Threading;
    using System.Threading.Tasks;

    using AngleSharp.Dom;

    using BlazorBlueprint.Primitives.Services;

    using Bunit;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;

    using Moq;

    using Mycelium.Bloom.Components.Layout;
    using Mycelium.Bloom.Components.Pages.Workspace;
    using Mycelium.Bloom.Core.Configuration;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Diagram;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.DetailsPanel;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.Diagram.Tools;
    using Mycelium.Bloom.ViewModel.NavigationRail;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.Bloom.ViewModel.WorkspaceEditor;

    using ReactiveUI;
    using ReactiveUI.Primitives;

    using SysML2.NET.Core.POCO.Root.Namespaces;

    using ActionMenuComponent = Mycelium.Bloom.Components.UI.Molecules.ActionMenu.ActionMenu;
    using AppHeaderComponent = Mycelium.Bloom.Components.UI.Organisms.AppHeader.AppHeader;
    using DetailsPanelComponent = Mycelium.Bloom.Components.UI.Organisms.DetailsPanel.DetailsPanel;
    using EditorWorkspaceComponent = Mycelium.Bloom.Components.UI.Organisms.EditorWorkspace.EditorWorkspace;
    using NavigationRailComponent = Mycelium.Bloom.Components.UI.Organisms.NavigationRail.NavigationRail;
    using ProjectBrowserComponent = Mycelium.Bloom.Components.UI.Organisms.ProjectBrowser.ProjectBrowser;
    using StatusBarComponent = Mycelium.Bloom.Components.UI.Organisms.StatusBar.StatusBar;
    using SysML2Element = SysML2.NET.Core.POCO.Root.Elements.IElement;
    using WorkspaceShellComponent = Mycelium.Bloom.Components.UI.Organisms.WorkspaceShell.WorkspaceShell;

    [TestFixture]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class ModellingTestFixture : BunitContext
    {
        [Test]
        public async Task VerifyRegisteredDiagramEditorOpensWithoutPageKindHandling()
        {
            var projection = new DiagramProjection([], []);
            var viewModel = new Mock<IDiagramViewModel>(MockBehavior.Strict);
            viewModel.SetupGet(value => value.Projection).Returns(projection);
            viewModel.SetupGet(value => value.CanAddElements).Returns(false);
            viewModel.SetupGet(value => value.Viewport).Returns(new DiagramViewport());
            viewModel.SetupGet(value => value.CanMoveNodes).Returns(false);
            viewModel.SetupGet(value => value.Tools).Returns(Mock.Of<IDiagramToolState>(state => state.Toolbox == ImmutableArray<DiagramToolPlacement>.Empty));
            viewModel.Setup(value => value.Dispose());
            var factory = new Mock<Func<SysML2Element, IDiagramViewModel>>(MockBehavior.Strict);
            factory.Setup(create => create(It.IsAny<SysML2Element>())).Returns(viewModel.Object);
            this.Services.AddSingleton(new DiagramEditorDescriptor("open-registered", "Registered diagram", "registered-diagram", factory.Object,
                typeof(Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas)));
            var composition = this.RegisterWorkspaceServices(3);
            using var navigation = composition.Navigation;
            this.SetRendererInfo(new RendererInfo("Static", false));
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            var group = composition.Editor.Groups[2];
            await FindAddTabMenu(modelling, group.Id).QuerySelector("button").ClickAsync();
            var actions = await this.portalHost.WaitForElementsAsync("[role='menuitem']", 4);
            await actions.Single(item => item.TextContent.Trim() == "Registered diagram").ClickAsync();
            var tab = group.ActiveTab;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tab.ViewTypeKey, Is.EqualTo("registered-diagram"));
                Assert.That(component.FindComponent<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>().Instance.ViewModel, Is.SameAs(viewModel.Object));
            }

            factory.Verify(create => create(It.IsAny<SysML2Element>()), Times.Once);
            await component.Find($"[data-testid='editor-workspace-tab-close'][data-tab-id='{tab.Id}']").ClickAsync();
            viewModel.Verify(value => value.Dispose(), Times.Once);
        }

        [Test]
        public async Task VerifyProductionMenuExcludesExample()
        {
            var composition = this.RegisterWorkspaceServices(3, development: false);
            using var navigation = composition.Navigation;
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            var group = composition.Editor.Groups[2];
            await FindAddTabMenu(modelling, group.Id).QuerySelector("button").ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.portalHost.FindAll("[role='menuitem']").Any(item => item.TextContent.Trim() == "General View"), Is.True);
                Assert.That(this.portalHost.FindAll("[role='menuitem']").Any(item => item.TextContent.Trim() == "General View example"), Is.False);
            }
        }

        [Test]
        public async Task VerifyExplicitSelectionFromIndependentBrowsersUnfoldsEvenForRepeatedObjects()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            await this.OpenProjectBrowserAsync(modelling, composition.Editor.Groups[1].Id);
            var panel = component.FindComponent<DetailsPanelComponent>().Instance;
            var panelViewModel = panel.ViewModel;
            var browsers = component.FindComponents<ProjectBrowserComponent>();
            Assert.That(browsers, Has.Count.EqualTo(2));
            foreach (var browser in browsers)
            {
                var node = browser.Instance.ViewModel.RootNodes[0];
                var rowSelector = $"[role='treeitem'][data-element-id='{node.ElementId}'] > .mb-project-browser-node__line > button";
                for (var click = 0; click < 2; click++)
                {
                    await component.InvokeAsync(() =>
                    {
                        composition.Context.SelectedElement = new SysML2.NET.Core.POCO.Root.Namespaces.Namespace { ElementId = "inspection-origin" };
                        panelViewModel.Inspect(node.SourceElement);
                    });
                    await component.Find("[data-testid='properties-collapse']").ClickAsync();
                    Assert.That(component.Find("[data-testid='properties-region']").HasAttribute("hidden"), Is.True);
                    await browser.Find(rowSelector).ClickAsync();
                    await component.WaitForAssertionAsync(() =>
                    {
                        using (Assert.EnterMultipleScope())
                        {
                            Assert.That(component.Find("[data-testid='properties-region']").HasAttribute("hidden"), Is.False);
                            Assert.That(composition.Context.SelectedElement, Is.SameAs(node.SourceElement));
                            Assert.That(panelViewModel.Presentation.Element, Is.SameAs(node.SourceElement));
                        }
                    });
                }
            }
            Assert.That(component.FindComponent<DetailsPanelComponent>().Instance.ViewModel, Is.SameAs(panelViewModel));
            foreach (var browser in composition.ProjectBrowsers)
            {
                browser.Verify(viewModel => viewModel.SelectNode(It.IsAny<ProjectBrowserNodeViewModel>()), Times.Exactly(2));
            }
            var retainedSelection = composition.Context.SelectedElement;
            await component.Find("[data-testid='properties-close']").ClickAsync();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Context.SelectedElement, Is.SameAs(retainedSelection));
                Assert.That(component.Find("[data-testid='properties-region']").HasAttribute("hidden"), Is.True);
            }
        }

        private static readonly double[] ExpectedDefaultGroupWeights = [300d, 320d, 868d];

        private static readonly string[] ExpectedWorkspaceBodyElementNames = ["aside", "div", "div", "aside"];

        private static readonly string[] ExpectedPlaceholderTabIconNames = ["file-text", "file-text"];

        private static readonly string[] ExpectedAddTabActions = ["Project Browser", "General View", "General View full (preview)"];

        private static readonly ReadOnlyObservableCollection<Type> EmptyElementTypes =
            new(new ObservableCollection<Type>());

        private IRenderedComponent<BbPortalHost> portalHost;

        private readonly Mock<IWorkspaceProjectViewModel> projectViewModel;

        private readonly List<WorkspaceProjectAddress> openedAddresses;

        public ModellingTestFixture()
        {
            this.Services.AddApplicationServices();
            BlueprintTestSetup.Configure(this);
            this.openedAddresses = [];
            this.projectViewModel = new Mock<IWorkspaceProjectViewModel>();
            this.projectViewModel.SetupGet(model => model.Open).Returns(ReactiveCommand.Create<WorkspaceProjectAddress, RxVoid>(address =>
            {
                this.openedAddresses.Add(address);
                return RxVoid.Default;
            }));
            this.Services.AddSingleton(this.projectViewModel.Object);
        }

        [TearDown]
        public Task TearDown()
        {
            return this.DisposeAsync().AsTask();
        }

        [TestCase(false, null, "http://localhost/")]
        [TestCase(false, "Error", "http://localhost/Error")]
        [TestCase(true, null, "http://localhost/")]
        public void VerifyTheWorkspaceLeavesWhereTheOpeningOfTheProjectChose(bool isNotFound, string leavePath, string expectedUri)
        {
            var composition = this.RegisterWorkspaceServices(1, modelLoaded: false);
            using var navigation = composition.Navigation;
            this.projectViewModel.SetupGet(model => model.IsNotFound).Returns(isNotFound);
            this.projectViewModel.SetupGet(model => model.LeavePath).Returns(leavePath);
            var manager = this.Services.GetRequiredService<NavigationManager>();
            var notFoundShown = false;
            manager.OnNotFound += (_, _) => notFoundShown = true;

            using var component = this.RenderWorkspaceLayoutWithModelling();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(notFoundShown, Is.EqualTo(isNotFound));
                Assert.That(manager.Uri, Is.EqualTo(expectedUri));
            }
        }

        [Test]
        public async Task VerifyTheWorkspaceOpensTheProjectOfItsAddressAndClosesItWhenRemoved()
        {
            var composition = this.RegisterWorkspaceServices(1, modelLoaded: false);
            using var navigation = composition.Navigation;
            var manager = this.Services.GetRequiredService<NavigationManager>();
            manager.NavigateTo("workspace/modeling?project=not-a-project&organization=orbital-systems");

            this.RenderWorkspaceLayoutWithModelling();
            manager.NavigateTo("workspace/modeling?project=not-a-project&organization=orbital-systems&selectedElement=element");
            manager.NavigateTo("workspace/modeling?project=other-project");
            var opened = this.openedAddresses.ToArray();
            await this.DisposeComponentsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(opened, Is.EqualTo(new[] { new WorkspaceProjectAddress("not-a-project", "orbital-systems"), new WorkspaceProjectAddress("other-project", null) }));
                this.projectViewModel.Verify(model => model.Close(), Times.Once);
            }
        }

        [Test]
        public async Task VerifyInitialGeneralViewUsesLoadedCanonicalRootWithoutChangingSelectionOrFocus()
        {
            var composition = this.RegisterWorkspaceServices(3, modelLoaded: false);
            using var navigation = composition.Navigation;
            using var component = this.Render<Modelling>();
            var thirdPanel = composition.Editor.Groups[2];
            var focused = composition.Editor.FocusedGroup;
            var inspected = new Namespace { DeclaredName = "Unrelated selection" };
            composition.Context.SelectedElement = inspected;
            Assert.That(thirdPanel.ActiveTab.Title, Is.EqualTo("Panel 3"));

            var browser = composition.ProjectBrowsers[0];
            browser.SetupGet(value => value.IsLoaded).Returns(true);
            await Task.Run(() => browser.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IProjectBrowserViewModel.IsLoaded))));

            await component.WaitForAssertionAsync(() =>
            {
                var canvas = component.FindComponent<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>();
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(thirdPanel.Tabs, Has.Count.EqualTo(1));
                    Assert.That(thirdPanel.ActiveTab.ViewTypeKey, Is.EqualTo("general-view"));
                    Assert.That(canvas.Instance.ViewModel.Projection.Nodes[0].Occurrence.Element, Is.SameAs(composition.ProjectBrowserNodes[0].SourceElement));
                    Assert.That(composition.Context.SelectedElement, Is.SameAs(inspected));
                    Assert.That(composition.Editor.FocusedGroup, Is.SameAs(focused));
                    Assert.That(component.Find("[aria-label='Panel 3']"), Is.Not.Null);
                    Assert.That(composition.Editor.Groups[1].ActiveTab.Title, Is.EqualTo("Panel 2"));
                }
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyLateModelLoadDoesNotReplaceUserSelectedPanelOrClosedSource(bool closeSource)
        {
            var composition = this.RegisterWorkspaceServices(3, modelLoaded: false);
            using var navigation = composition.Navigation;
            using var component = this.Render<Modelling>();
            var thirdPanel = composition.Editor.Groups[2];

            if (closeSource)
            {
                var sourceTab = composition.Editor.Groups[0].ActiveTab;
                await component.Find($"[data-testid='editor-workspace-tab-close'][data-tab-id='{sourceTab.Id}']").ClickAsync();
            }
            else
            {
                await this.OpenProjectBrowserAsync(component, thirdPanel.Id);
            }

            var retainedTab = thirdPanel.ActiveTab;
            var browser = composition.ProjectBrowsers[0];
            browser.SetupGet(value => value.IsLoaded).Returns(true);
            await component.InvokeAsync(() => browser.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs(nameof(IProjectBrowserViewModel.IsLoaded))));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(thirdPanel.ActiveTab, Is.SameAs(retainedTab));
                Assert.That(component.FindComponents<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>(), Is.Empty);
            }
        }

        [Test]
        public async Task VerifyGeneralViewUsesInjectedProjectionAndViewModelFactory()
        {
            SysML2Element root = null;
            var projection = new DiagramProjection([], []);
            var projector = new Mock<IGeneralViewProjector>(MockBehavior.Strict);
            projector.Setup(service => service.CreateOverviewForRoot(It.Is<SysML2Element>(element => ReferenceEquals(element, root)))).Returns(projection);
            var diagram = new Mock<IDiagramViewModel>(MockBehavior.Strict);
            diagram.SetupGet(viewModel => viewModel.Projection).Returns(projection);
            diagram.SetupGet(viewModel => viewModel.CanAddElements).Returns(false);
            diagram.SetupGet(viewModel => viewModel.Viewport).Returns(new DiagramViewport());
            diagram.SetupGet(viewModel => viewModel.CanMoveNodes).Returns(false);
            diagram.SetupGet(viewModel => viewModel.Tools).Returns(Mock.Of<IDiagramToolState>(state => state.Toolbox == ImmutableArray<DiagramToolPlacement>.Empty));
            diagram.Setup(viewModel => viewModel.Dispose());
            var factory = new Mock<Func<DiagramProjection, IDiagramViewModel>>(MockBehavior.Strict);
            factory.Setup(create => create(It.Is<DiagramProjection>(value => ReferenceEquals(value, projection)))).Returns(diagram.Object);
            var composition = this.RegisterWorkspaceServices(2, generalViewProjector: projector.Object, createDiagram: factory.Object);
            using var navigation = composition.Navigation;
            this.SetRendererInfo(new RendererInfo("Static", false));
            using var component = this.RenderWorkspaceLayoutWithModelling();
            root = composition.ProjectBrowserNodes[0].SourceElement;
            var selected = new Namespace { DeclaredName = "Unrelated selected element" };
            composition.Context.SelectedElement = selected;
            var modelling = component.FindComponent<Modelling>();
            var group = composition.Editor.Groups[1];

            await FindAddTabMenu(modelling, group.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("General View").ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(component.FindComponent<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>().Instance.ViewModel, Is.SameAs(diagram.Object));
                Assert.That(composition.Context.SelectedElement, Is.SameAs(selected));
            }
            projector.Verify(service => service.CreateOverviewForRoot(root), Times.Once);
            factory.Verify(create => create(It.IsAny<DiagramProjection>()), Times.Once);
            var tab = group.ActiveTab;
            await component.Find($"[data-testid='editor-workspace-tab-close'][data-tab-id='{tab.Id}']").ClickAsync();
            diagram.Verify(viewModel => viewModel.Dispose(), Times.Once);
        }

        [Test]
        public async Task VerifyGeneralViewTabsOwnIndependentStateAndDisposeOnClose()
        {
            var composition = this.RegisterWorkspaceServices(3);
            this.SetRendererInfo(new RendererInfo("Server", true));
            using var navigation = composition.Navigation;
            this.JSInterop.Mode = JSRuntimeMode.Loose;
            this.JSInterop.Setup<Blazor.Diagrams.Core.Geometry.Rectangle>("ZBlazorDiagrams.getBoundingClientRect", _ => true)
                .SetResult(new Blazor.Diagrams.Core.Geometry.Rectangle(0, 0, 1000, 700));
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            var group = composition.Editor.Groups[2];
            await FindAddTabMenu(modelling, group.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("General View").ClickAsync();
            var firstTab = group.ActiveTab;
            Assert.That(firstTab.ViewTypeKey, Is.EqualTo("general-view"));
            var first = component.FindComponent<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>().Instance.ViewModel;
            await FindAddTabMenu(modelling, group.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("General View").ClickAsync();
            var second = component.FindComponent<Mycelium.Bloom.Components.UI.Organisms.Diagram.DiagramCanvas>().Instance.ViewModel;
            Assert.That(second, Is.Not.SameAs(first));
            var secondViewport = second.Viewport;
            first.ChangeZoom(200);
            Assert.That(second.Viewport, Is.EqualTo(secondViewport));
            var element = first.Projection.Nodes[0].Occurrence.Element;
            Assert.DoesNotThrow(() => first.Select(element));
            await component.Find($"[data-testid='editor-workspace-tab-close'][data-tab-id='{firstTab.Id}']").ClickAsync();
            Assert.Throws<ObjectDisposedException>(() => first.Select(element));
            Assert.DoesNotThrow(() => second.Select(second.Projection.Nodes[0].Occurrence.Element));
        }

        [Test]
        public void VerifyRenderComposesEditorBodyFromInjectedState()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var shell = component.FindComponent<WorkspaceShellComponent>();
            var navigation = component.FindComponent<NavigationRailComponent>();
            var editorWorkspace = component.FindComponent<EditorWorkspaceComponent>();
            var projectBrowser = component.FindComponent<ProjectBrowserComponent>();
            var detailsPanel = component.FindComponent<DetailsPanelComponent>();
            var shellRoot = component.Find("section.mb-workspace-shell");
            var shellBody = component.Find(".mb-workspace-shell__body");
            var navigationRoot = component.Find("nav.mb-navigation-rail");
            var renderedWeights = composition.Editor.Groups
                .Select(group => editorWorkspace.Instance.InitialGroupWeights[group.Id])
                .ToArray();
            var addTabMenus = component.FindComponents<ActionMenuComponent>();
            var renderedTabIcons = component.FindAll("[data-testid='workspace-editor-tab-icon']")
                .ToDictionary(
                    icon => Guid.Parse(icon.GetAttribute("data-tab-id")),
                    icon => icon.GetAttribute("data-icon-name"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(shell.Instance.FullApplication, Is.True);
                Assert.That(shellRoot.GetAttribute("role"), Is.EqualTo("main"));
                Assert.That(shellRoot.GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));
                Assert.That(composition.Navigation.PresentationMode,
                    Is.EqualTo(NavigationRailPresentationMode.ExpandOnHover));
                Assert.That(shell.Instance.RightPanelResizable, Is.True);
                Assert.That(shell.Instance.RightPanelWidth, Is.EqualTo(380));
                Assert.That(navigation.Instance.ViewModel, Is.SameAs(composition.Navigation));
                Assert.That(navigationRoot.GetAttribute("style"), Is.Null);
                Assert.That(editorWorkspace.Instance.ViewModel, Is.SameAs(composition.Editor));
                Assert.That(editorWorkspace.Instance.AddTabControl, Is.Not.Null);
                Assert.That(editorWorkspace.Instance.AddTabRequested.HasDelegate, Is.False);
                Assert.That(editorWorkspace.Instance.TabClosed.HasDelegate, Is.True);
                Assert.That(editorWorkspace.Instance.TabLeadingContent, Is.Not.Null);
                Assert.That(projectBrowser.Instance.ViewModel, Is.SameAs(composition.ProjectBrowsers[0].Object));
                Assert.That(detailsPanel.Instance.ViewModel.Presentation?.Element, Is.SameAs(composition.Context.SelectedElement));
                Assert.That(component.FindComponents<AppHeaderComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindComponents<NavigationRailComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindComponents<EditorWorkspaceComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindComponents<ProjectBrowserComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindComponents<DetailsPanelComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindComponents<StatusBarComponent>(), Has.Count.EqualTo(1));
                Assert.That(component.FindAll("main"), Is.Empty);
                Assert.That(component.Find(".mb-workspace-shell__main h1").TextContent.Trim(),
                    Is.EqualTo("Modelling"));
                Assert.That(component.Find(".mb-workspace-layout__brand"), Is.Not.Null);
                Assert.That(component.Find("header.mb-app-header").GetAttribute("style"),
                    Does.Contain("height: 48px"));
                Assert.That(shellBody.Children.Select(element => element.LocalName),
                    Is.EqualTo(ExpectedWorkspaceBodyElementNames));
                Assert.That(component.FindAll(".mb-editor-workspace [data-testid='workspace-project-browser']"),
                    Has.Count.EqualTo(1));
                Assert.That(component.FindAll(".mb-workspace-shell__right-panel [data-testid='workspace-details-panel']"),
                    Has.Count.EqualTo(1));
                Assert.That(composition.Editor.Groups, Has.Count.EqualTo(3));
                Assert.That(composition.Editor.Groups.All(group => group.Tabs.Count == 1), Is.True);
                Assert.That(composition.Editor.Groups[0].ActiveTab.Title, Is.EqualTo("Project Browser"));
                Assert.That(composition.Editor.Groups[0].ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                Assert.That(composition.Editor.Groups[1].ActiveTab.ViewTypeKey, Is.EqualTo("placeholder"));
                Assert.That(composition.Editor.Groups[2].ActiveTab.ViewTypeKey, Is.EqualTo("general-view"));
                Assert.That(renderedWeights, Is.EqualTo(ExpectedDefaultGroupWeights));
                Assert.That(component.FindAll("[data-testid='workspace-editor-placeholder']"),
                    Has.Count.EqualTo(1));
                Assert.That(addTabMenus, Has.Count.EqualTo(3));
                Assert.That(
                    addTabMenus.All(menu => menu.Instance.Items.Select(item => item.Symbol)
                        .SequenceEqual(new SymbolIconName?[] { SymbolIconName.Tree, SymbolIconName.Document, SymbolIconName.Document })),
                    Is.True);
                Assert.That(renderedTabIcons[composition.Editor.Groups[0].ActiveTab.Id], Is.EqualTo("list-tree"));
                Assert.That(
                    composition.Editor.Groups.Skip(1)
                        .Select(group => renderedTabIcons[group.ActiveTab.Id]),
                    Is.EqualTo(ExpectedPlaceholderTabIconNames));
            }

            Assert.That(
                component.Find($"[data-testid='workspace-project-browser'][data-tab-id='{composition.Editor.Groups[0].ActiveTab.Id}']"),
                Is.Not.Null);

            foreach (var group in composition.Editor.Groups.Where(group => group.ActiveTab.ViewTypeKey == "placeholder"))
            {
                Assert.That(
                    component.Find($"[data-testid='workspace-editor-placeholder'][data-tab-id='{group.ActiveTab.Id}']"),
                    Is.Not.Null);
            }
        }

        [TestCase(1, 1, false)]
        [TestCase(2, 2, false)]
        [TestCase(5, 3, true)]
        public void VerifyPlaceholderInitializationRespectsMaximumGroupCount(
            int maximumGroupCount,
            int expectedGroupCount,
            bool expectsFigmaWeights)
        {
            var composition = this.RegisterWorkspaceServices(maximumGroupCount);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var editorWorkspace = component.FindComponent<EditorWorkspaceComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Editor.MaximumGroupCount, Is.EqualTo(maximumGroupCount));
                Assert.That(composition.Editor.Groups, Has.Count.EqualTo(expectedGroupCount));
                Assert.That(composition.Editor.Groups.All(group => group.Tabs.Count == 1), Is.True);
                Assert.That(component.FindAll("[data-testid='editor-workspace-group']"),
                    Has.Count.EqualTo(expectedGroupCount));
                Assert.That(component.FindAll("[data-testid='workspace-project-browser']"), Has.Count.EqualTo(1));
                Assert.That(component.FindAll("[data-testid='workspace-editor-placeholder']"),
                    Has.Count.EqualTo(expectedGroupCount == 3 ? 1 : expectedGroupCount - 1));
                Assert.That(composition.Editor.Groups[0].ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                Assert.That(composition.Editor.Groups.Skip(1).Take(1)
                    .All(group => group.ActiveTab.ViewTypeKey == "placeholder"), Is.True);
                if (expectedGroupCount == 3)
                {
                    Assert.That(composition.Editor.Groups[2].ActiveTab.ViewTypeKey, Is.EqualTo("general-view"));
                }
                Assert.That(editorWorkspace.Instance.InitialGroupWeights,
                    Has.Count.EqualTo(expectsFigmaWeights ? 3 : 0));
            }
        }

        [Test]
        public void VerifyExistingWorkspaceStateIsNotReplacedByPlaceholders()
        {
            var composition = this.RegisterWorkspaceServices(3);
            var initialGroup = composition.Editor.Groups.Single();
            Assert.That(
                composition.Editor.TryOpenTab(initialGroup.Id, "Existing editor", "placeholder", out var existingTab),
                Is.True);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var editorWorkspace = component.FindComponent<EditorWorkspaceComponent>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Editor.Groups, Has.Count.EqualTo(1));
                Assert.That(initialGroup.Tabs, Has.Count.EqualTo(1));
                Assert.That(initialGroup.ActiveTab, Is.SameAs(existingTab));
                Assert.That(editorWorkspace.Instance.InitialGroupWeights, Is.Empty);
                Assert.That(component.Find("[data-testid='workspace-editor-placeholder']")
                    .GetAttribute("data-tab-id"), Is.EqualTo(existingTab.Id.ToString()));
                Assert.That(component.Find("[data-testid='workspace-editor-placeholder'] strong")
                    .TextContent, Is.EqualTo("Existing editor"));
            }
        }

        [Test]
        public async Task VerifyAddTabOffersSupportedViewsAndTargetsExactOwningGroup()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var targetGroup = composition.Editor.Groups[1];
            var addMenu = FindAddTabMenu(component, targetGroup.Id);
            var addButton = addMenu.QuerySelector("button");

            await addButton.ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(addButton.GetAttribute("aria-label"), Is.EqualTo("Add tab to Panel 2"));
                Assert.That(addButton.GetAttribute("title"), Is.EqualTo("Add tab"));
                Assert.That(composition.Editor.Groups[0].Tabs, Has.Count.EqualTo(1));
                Assert.That(targetGroup.Tabs, Has.Count.EqualTo(1));
                Assert.That(composition.Editor.Groups[2].Tabs, Has.Count.EqualTo(1));
            }

            var projectBrowserAction = this.FindPortalledMenuItem("Project Browser");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.portalHost.FindAll("[role='menuitem']").Select(item => item.TextContent.Trim()), Is.EqualTo(ExpectedAddTabActions));
                Assert.That(projectBrowserAction.QuerySelector("svg"), Is.Not.Null);
            }

            await projectBrowserAction.ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Editor.Groups[0].Tabs, Has.Count.EqualTo(1));
                    Assert.That(targetGroup.Tabs, Has.Count.EqualTo(2));
                    Assert.That(composition.Editor.Groups[2].Tabs, Has.Count.EqualTo(1));
                    Assert.That(composition.Editor.FocusedGroup, Is.SameAs(targetGroup));
                    Assert.That(targetGroup.ActiveTab.Title, Is.EqualTo("Project Browser"));
                    Assert.That(targetGroup.ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                    Assert.That(component.Find(
                            $"[data-testid='workspace-editor-tab-icon'][data-tab-id='{targetGroup.ActiveTab.Id}']")
                        .GetAttribute("data-icon-name"), Is.EqualTo("list-tree"));
                }
            });
        }

        [Test]
        public async Task VerifyProjectBrowserActionRemainsEnabledWhileBrowserExists()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var targetGroup = composition.Editor.Groups[1];

            await FindAddTabMenu(component, targetGroup.Id).QuerySelector("button").ClickAsync();
            var projectBrowserAction = this.FindPortalledMenuItem("Project Browser");

            Assert.That(projectBrowserAction.GetAttribute("aria-disabled"), Is.Not.EqualTo("true"));
        }

        [Test]
        public async Task VerifyMultipleProjectBrowsersOpenIndependentlyInSameGroup()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var group = composition.Editor.Groups[0];
            var firstTab = group.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");
            var firstRenderedBrowser = component.FindComponent<ProjectBrowserComponent>().Instance;
            composition.ProjectBrowsers[0].Object.FilterText = "first browser filter";

            await this.OpenProjectBrowserAsync(component, group.Id);
            composition.ProjectBrowsers[1].Object.FilterText = "second browser filter";

            await component.WaitForAssertionAsync(() =>
            {
                var projectBrowserTabs = group.Tabs
                    .Where(tab => tab.ViewTypeKey == "project-browser")
                    .ToArray();
                var secondTab = projectBrowserTabs[1];

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(projectBrowserTabs, Has.Length.EqualTo(2));
                    Assert.That(secondTab.Id, Is.Not.EqualTo(firstTab.Id));
                    Assert.That(projectBrowserTabs.All(tab => tab.ViewTypeKey == "project-browser"), Is.True);
                    Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(2));
                    Assert.That(composition.ProjectBrowsers[1].Object,
                        Is.Not.SameAs(composition.ProjectBrowsers[0].Object));
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, secondTab.Id),
                        Is.SameAs(composition.ProjectBrowsers[1].Object));
                    Assert.That(component.FindComponent<ProjectBrowserComponent>().Instance,
                        Is.Not.SameAs(firstRenderedBrowser));
                }
            });

            var secondRenderedBrowser = component.FindComponent<ProjectBrowserComponent>().Instance;

            await component.Find(
                    $"[data-testid='editor-workspace-tab'][data-group-id='{group.Id}'][data-tab-id='{firstTab.Id}']")
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, firstTab.Id),
                        Is.SameAs(composition.ProjectBrowsers[0].Object));
                    Assert.That(composition.ProjectBrowsers[0].Object.FilterText, Is.EqualTo("first browser filter"));
                    Assert.That(composition.ProjectBrowsers[1].Object.FilterText, Is.EqualTo("second browser filter"));
                    Assert.That(component.FindComponent<ProjectBrowserComponent>().Instance,
                        Is.Not.SameAs(secondRenderedBrowser));
                }
            });
        }

        [Test]
        public async Task VerifyRapidProjectBrowserTabSwitchingLoadsEveryStillOpenInstance()
        {
            const int projectBrowserCount = 5;
            using var releaseLoad = new ManualResetEventSlim();
            using var allLoadsStarted = new CountdownEvent(projectBrowserCount);
            var model = new Mock<INamespace>();
            model.SetupGet(x => x.ElementId).Returns("root");
            model.SetupGet(x => x.DeclaredName).Returns("Root");
            model.SetupGet(x => x.ownedElement).Returns([]);
            model.SetupGet(x => x.OwnedRelationship).Returns([]);
            var modelLoaderService = new Mock<IModelLoaderService>();
            modelLoaderService
                .Setup(x => x.LoadQuantitiesModel())
                .Returns(() =>
                {
                    allLoadsStarted.Signal();

                    if (!releaseLoad.Wait(TimeSpan.FromSeconds(10)))
                    {
                        throw new TimeoutException("The test did not release model loading.");
                    }

                    return model.Object;
                });
            var projectBrowserViewModels = new List<ProjectBrowserViewModel>();
            var composition = this.RegisterWorkspaceServices(
                3,
                context =>
                {
                    var viewModel = new ProjectBrowserViewModel(
                        modelLoaderService.Object,
                        context);
                    projectBrowserViewModels.Add(viewModel);

                    return viewModel;
                });

            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var group = composition.Editor.Groups[0];

            for (var index = 1; index < projectBrowserCount; index++)
            {
                await this.OpenProjectBrowserAsync(component, group.Id);
            }

            Assert.That(allLoadsStarted.Wait(TimeSpan.FromSeconds(10)), Is.True);
            var projectBrowserTabs = group.Tabs
                .Where(tab => tab.ViewTypeKey == "project-browser")
                .ToArray();

            foreach (var tab in projectBrowserTabs.Concat(projectBrowserTabs.Reverse()))
            {
                await component.Find(
                        $"[data-testid='editor-workspace-tab'][data-group-id='{group.Id}'][data-tab-id='{tab.Id}']")
                    .ClickAsync();
            }

            var initializationCompletions = projectBrowserViewModels
                .Select(viewModel => new
                {
                    ViewModel = viewModel,
                    Completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)
                })
                .ToArray();
            var loadedHandlers = initializationCompletions
                .Select(completion => new PropertyChangedEventHandler((_, args) =>
                {
                    if (args.PropertyName is nameof(ProjectBrowserViewModel.IsLoaded) or nameof(ProjectBrowserViewModel.IsLoading)
                        && completion.ViewModel.IsLoaded && !completion.ViewModel.IsLoading)
                    {
                        completion.Completion.TrySetResult(true);
                    }
                }))
                .ToArray();

            for (var index = 0; index < initializationCompletions.Length; index++)
            {
                initializationCompletions[index].ViewModel.PropertyChanged += loadedHandlers[index];
            }

            try
            {
                releaseLoad.Set();
                await Task.WhenAll(initializationCompletions
                    .Select(completion => completion.Completion.Task.WaitAsync(TimeSpan.FromSeconds(10))));
            }
            finally
            {
                for (var index = 0; index < initializationCompletions.Length; index++)
                {
                    initializationCompletions[index].ViewModel.PropertyChanged -= loadedHandlers[index];
                }
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projectBrowserTabs, Has.Length.EqualTo(projectBrowserCount));
                Assert.That(projectBrowserViewModels, Has.Count.EqualTo(projectBrowserCount));
                Assert.That(projectBrowserViewModels.All(viewModel => viewModel.IsLoaded), Is.True);
                Assert.That(projectBrowserViewModels.All(viewModel => !viewModel.IsLoading), Is.True);
                Assert.That(projectBrowserViewModels.All(viewModel => viewModel.ErrorMessage.Length == 0), Is.True);
                Assert.That(projectBrowserViewModels.Select(viewModel => viewModel.RootNodes[0]).Distinct().ToArray(),
                    Has.Length.EqualTo(projectBrowserCount));
                modelLoaderService.Verify(
                    loader => loader.LoadQuantitiesModel(),
                    Times.Exactly(projectBrowserCount));
            }
        }

        [Test]
        public async Task VerifyMultipleProjectBrowsersOpenIndependentlyInDifferentGroups()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var firstGroup = composition.Editor.Groups[0];
            var secondGroup = composition.Editor.Groups[1];
            var firstTab = firstGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");

            await this.OpenProjectBrowserAsync(component, secondGroup.Id);

            await component.WaitForAssertionAsync(() =>
            {
                var secondTab = secondGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(firstTab.Id, Is.Not.EqualTo(secondTab.Id));
                    Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(2));
                    Assert.That(component.FindComponents<ProjectBrowserComponent>(), Has.Count.EqualTo(2));
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, firstTab.Id),
                        Is.SameAs(composition.ProjectBrowsers[0].Object));
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, secondTab.Id),
                        Is.SameAs(composition.ProjectBrowsers[1].Object));
                }
            });
        }

        [Test]
        public void VerifyExistingProjectBrowserTabIsComposedAtInitializationBoundary()
        {
            var composition = this.RegisterWorkspaceServices(3);
            var group = composition.Editor.Groups.Single();
            Assert.That(
                composition.Editor.TryOpenTab(group.Id, "Project Browser", "project-browser", out var tab),
                Is.True);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(1));
                Assert.That(
                    GetRenderedProjectBrowserViewModel(component, tab.Id),
                    Is.SameAs(composition.ProjectBrowsers[0].Object));
                Assert.That(component.FindAll("[data-testid='workspace-project-browser-unavailable']"), Is.Empty);
            }
        }

        [Test]
        public async Task VerifyProjectBrowserActionTargetsExactGroupAndFreshViewModel()
        {
            var composition = this.RegisterWorkspaceServices(3);
            var initialGroup = composition.Editor.Groups.Single();
            var existingEditorOpened = composition.Editor.TryOpenTab(
                initialGroup.Id,
                "Existing editor",
                "placeholder",
                out _);
            var targetGroupAdded = composition.Editor.TryAddGroup(out var targetGroup);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(existingEditorOpened, Is.True);
                Assert.That(targetGroupAdded, Is.True);
            }

            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();

            await FindAddTabMenu(component, targetGroup.Id).QuerySelector("button").ClickAsync();
            var projectBrowserAction = this.FindPortalledMenuItem("Project Browser");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(projectBrowserAction.GetAttribute("aria-disabled"), Is.Not.EqualTo("true"));
                Assert.That(projectBrowserAction.QuerySelector("svg"), Is.Not.Null);
            }

            await projectBrowserAction.ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                var browserTab = targetGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");
                var renderedBrowser = component.FindComponent<ProjectBrowserComponent>();

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(initialGroup.Tabs, Has.Count.EqualTo(1));
                    Assert.That(targetGroup.Tabs, Has.Count.EqualTo(1));
                    Assert.That(targetGroup.ActiveTab, Is.SameAs(browserTab));
                    Assert.That(composition.Editor.FocusedGroup, Is.SameAs(targetGroup));
                    Assert.That(renderedBrowser.Instance.ViewModel, Is.SameAs(composition.ProjectBrowsers[0].Object));
                    Assert.That(component.Find("[data-testid='workspace-project-browser']")
                        .GetAttribute("data-tab-id"), Is.EqualTo(browserTab.Id.ToString()));
                    Assert.That(component.Find(
                            $"[data-testid='workspace-editor-tab-icon'][data-tab-id='{browserTab.Id}']")
                        .GetAttribute("data-icon-name"), Is.EqualTo("list-tree"));
                }
            });
        }

        [Test]
        public async Task VerifyClosingProjectBrowserReleasesInstanceAndAllowsReplacement()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var projectBrowserTab = composition.Editor.Groups[0].Tabs.Single();
            var closeButton = component.FindAll("[data-testid='editor-workspace-tab-close']")
                .Single(button => button.GetAttribute("data-tab-id") == projectBrowserTab.Id.ToString());

            await closeButton.ClickAsync();

            await component.WaitForAssertionAsync(() =>
                Assert.That(composition.Editor.Groups.SelectMany(group => group.Tabs)
                    .Any(tab => tab.ViewTypeKey == "project-browser"), Is.False));

            composition.ProjectBrowsers[0].Verify(viewModel => viewModel.Dispose(), Times.Once);

            var targetGroup = composition.Editor.Groups[0];
            await FindAddTabMenu(component, targetGroup.Id).QuerySelector("button").ClickAsync();
            var projectBrowserAction = this.FindPortalledMenuItem("Project Browser");

            Assert.That(projectBrowserAction.GetAttribute("aria-disabled"), Is.Not.EqualTo("true"));

            await projectBrowserAction.ClickAsync();
            await component.WaitForAssertionAsync(() =>
                Assert.That(targetGroup.Tabs.Any(tab => tab.ViewTypeKey == "project-browser"), Is.True));

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(targetGroup.ActiveTab.Title, Is.EqualTo("Project Browser"));
                    Assert.That(targetGroup.ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                    Assert.That(composition.Editor.Groups.SelectMany(group => group.Tabs)
                        .Count(tab => tab.ViewTypeKey == "project-browser"), Is.EqualTo(1));
                    Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(2));
                    Assert.That(composition.ProjectBrowsers[1].Object,
                        Is.Not.SameAs(composition.ProjectBrowsers[0].Object));
                }
            });
        }

        [Test]
        public async Task VerifyClosingAllWorkspaceTabsAllowsProjectBrowserInRemainingGroup()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var tabs = composition.Editor.RenderState.Groups
                .SelectMany(group => group.Tabs.Select(tab => (GroupId: group.Id, TabId: tab.Id)))
                .ToArray();

            foreach (var tab in tabs)
            {
                await component.Find($"[data-testid='editor-workspace-tab-close'][data-group-id='{tab.GroupId}'][data-tab-id='{tab.TabId}']")
                    .ClickAsync();
            }

            await component.WaitForAssertionAsync(() =>
                Assert.That(composition.Editor.RenderState.Groups.SelectMany(group => group.Tabs), Is.Empty));

            var remainingGroup = composition.Editor.Groups.Single();
            await FindAddTabMenu(component, remainingGroup.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("Project Browser").ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(remainingGroup.ActiveTab.Title, Is.EqualTo("Project Browser"));
                    Assert.That(remainingGroup.ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                }
            });
        }

        [Test]
        public async Task VerifyClosingPlaceholdersRetainsProjectBrowserAndAllowsAnotherInstance()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var placeholderTabs = composition.Editor.RenderState.Groups
                .SelectMany(group => group.Tabs
                    .Where(tab => tab.Item.ViewTypeKey != "project-browser")
                    .Select(tab => (GroupId: group.Id, TabId: tab.Id)))
                .ToArray();

            foreach (var tab in placeholderTabs)
            {
                await component.Find($"[data-testid='editor-workspace-tab-close'][data-group-id='{tab.GroupId}'][data-tab-id='{tab.TabId}']")
                    .ClickAsync();
            }

            await component.WaitForAssertionAsync(() =>
            {
                Assert.That(composition.Editor.RenderState.Groups.SelectMany(group => group.Tabs)
                    .Single().Item.ViewTypeKey, Is.EqualTo("project-browser"));
            });

            var browserGroup = composition.Editor.Groups.Single();
            await FindAddTabMenu(component, browserGroup.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("Project Browser").ClickAsync();

            await component.WaitForAssertionAsync(() =>
                Assert.That(browserGroup.Tabs.Count(tab => tab.ViewTypeKey == "project-browser"), Is.EqualTo(2)));
        }

        [Test]
        public async Task VerifyClosingFinalProjectBrowserAllowsReopeningWhenWorkspaceBecomesEmpty()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var placeholderTabs = composition.Editor.RenderState.Groups
                .SelectMany(group => group.Tabs
                    .Where(tab => tab.Item.ViewTypeKey != "project-browser")
                    .Select(tab => (GroupId: group.Id, TabId: tab.Id)))
                .ToArray();

            foreach (var tab in placeholderTabs)
            {
                await component.Find($"[data-testid='editor-workspace-tab-close'][data-group-id='{tab.GroupId}'][data-tab-id='{tab.TabId}']")
                    .ClickAsync();
            }

            await component.WaitForAssertionAsync(() =>
                Assert.That(composition.Editor.RenderState.Groups.SelectMany(group => group.Tabs)
                    .Single().Item.ViewTypeKey, Is.EqualTo("project-browser")));

            var projectBrowserTab = composition.Editor.RenderState.Groups
                .SelectMany(group => group.Tabs.Select(tab => (GroupId: group.Id, TabId: tab.Id)))
                .Single();
            await component.Find($"[data-testid='editor-workspace-tab-close'][data-group-id='{projectBrowserTab.GroupId}'][data-tab-id='{projectBrowserTab.TabId}']")
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
                Assert.That(composition.Editor.RenderState.Groups.SelectMany(group => group.Tabs), Is.Empty));

            var remainingGroup = composition.Editor.Groups.Single();
            await FindAddTabMenu(component, remainingGroup.Id).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("Project Browser").ClickAsync();

            await component.WaitForAssertionAsync(() =>
                Assert.That(remainingGroup.ActiveTab.ViewTypeKey, Is.EqualTo("project-browser")));
        }

        [Test]
        public async Task VerifyMovingProjectBrowserRetainsTabAndViewModelIdentity()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var sourceGroup = composition.Editor.Groups[0];
            var destinationGroup = composition.Editor.Groups[1];
            var projectBrowserTab = sourceGroup.Tabs.Single();
            composition.ProjectBrowsers[0].Object.FilterText = "retained after move";

            Assert.That(
                composition.Editor.MoveTab(sourceGroup.Id, projectBrowserTab.Id, destinationGroup.Id),
                Is.True);

            await component.WaitForAssertionAsync(() =>
            {
                var renderedBrowser = component.FindComponent<ProjectBrowserComponent>();

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Editor.Groups, Does.Not.Contain(sourceGroup));
                    Assert.That(destinationGroup.Tabs.Any(tab => ReferenceEquals(tab, projectBrowserTab)), Is.True);
                    Assert.That(destinationGroup.ActiveTab, Is.SameAs(projectBrowserTab));
                    Assert.That(renderedBrowser.Instance.ViewModel, Is.SameAs(composition.ProjectBrowsers[0].Object));
                    Assert.That(renderedBrowser.Instance.ViewModel.FilterText, Is.EqualTo("retained after move"));
                    Assert.That(component.Find("[data-testid='workspace-project-browser']")
                        .GetAttribute("data-tab-id"), Is.EqualTo(projectBrowserTab.Id.ToString()));
                }
            });

            await FindAddTabMenu(component, destinationGroup.Id).QuerySelector("button").ClickAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.FindPortalledMenuItem("Project Browser").GetAttribute("aria-disabled"),
                    Is.Not.EqualTo("true"));
                Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyMovingProjectBrowserToNewSplitRetainsTabAndViewModelIdentity()
        {
            var composition = this.RegisterWorkspaceServices(4);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var sourceGroup = composition.Editor.Groups[0];
            var splitAfterGroup = composition.Editor.Groups[1];
            var projectBrowserTab = sourceGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");
            var projectBrowserViewModel = composition.ProjectBrowsers[0].Object;
            projectBrowserViewModel.FilterText = "retained after split";

            Assert.That(
                composition.Editor.TryMoveTabToNewGroup(
                    sourceGroup.Id,
                    projectBrowserTab.Id,
                    splitAfterGroup.Id,
                    out var newGroup),
                Is.True);

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(newGroup.Tabs.Single(), Is.SameAs(projectBrowserTab));
                    Assert.That(newGroup.Tabs.Single().Id, Is.EqualTo(projectBrowserTab.Id));
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, projectBrowserTab.Id),
                        Is.SameAs(projectBrowserViewModel));
                    Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(1));
                    Assert.That(projectBrowserViewModel.FilterText, Is.EqualTo("retained after split"));
                }
            });
        }

        [Test]
        public async Task VerifyClosingOneOfManyProjectBrowsersDisposesOnlyOwnedInstance()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var group = composition.Editor.Groups[0];

            await this.OpenProjectBrowserAsync(component, group.Id);
            await this.OpenProjectBrowserAsync(component, group.Id);

            var projectBrowserTabs = group.Tabs
                .Where(tab => tab.ViewTypeKey == "project-browser")
                .ToArray();
            var middleTab = projectBrowserTabs[1];

            await component.Find(
                    $"[data-testid='editor-workspace-tab-close'][data-group-id='{group.Id}'][data-tab-id='{middleTab.Id}']")
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(group.Tabs.Count(tab => tab.ViewTypeKey == "project-browser"), Is.EqualTo(2));
                    composition.ProjectBrowsers[0].Verify(viewModel => viewModel.Dispose(), Times.Never);
                    composition.ProjectBrowsers[1].Verify(viewModel => viewModel.Dispose(), Times.Once);
                    composition.ProjectBrowsers[2].Verify(viewModel => viewModel.Dispose(), Times.Never);
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, projectBrowserTabs[2].Id),
                        Is.SameAs(composition.ProjectBrowsers[2].Object));
                }
            });

            await component.Find(
                    $"[data-testid='editor-workspace-tab'][data-group-id='{group.Id}'][data-tab-id='{projectBrowserTabs[0].Id}']")
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
                Assert.That(
                    GetRenderedProjectBrowserViewModel(component, projectBrowserTabs[0].Id),
                    Is.SameAs(composition.ProjectBrowsers[0].Object)));
        }

        [Test]
        public async Task VerifyClosingInitializingProjectBrowserDoesNotAffectAnotherInstance()
        {
            using var filterPresentationOwner = new ProjectBrowserViewModel(
                new Mock<IModelLoaderService>(MockBehavior.Strict).Object,
                new ContextAwareService());
            var inactiveFilterPresentation = filterPresentationOwner.FilterPresentation;
            var initialization = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ObservableCollection<ProjectBrowserNodeViewModel> initializingMutableRoots = [];
            var initializingRoots = new ReadOnlyObservableCollection<ProjectBrowserNodeViewModel>(
                initializingMutableRoots);
            var initializingViewModel = new Mock<IProjectBrowserViewModel>(MockBehavior.Strict);
            initializingViewModel.SetupProperty(browser => browser.IsInspectionActive);
            initializingViewModel.SetupGet(browser => browser.InspectedNode).Returns((ProjectBrowserNodeViewModel)null);
            var survivingNode = ProjectBrowserNodeTestFactory.CreateNamespaceNode("surviving", "Surviving");
            ObservableCollection<ProjectBrowserNodeViewModel> survivingMutableRoots = [survivingNode];
            var survivingRoots = new ReadOnlyObservableCollection<ProjectBrowserNodeViewModel>(
                survivingMutableRoots);
            var survivingViewModel = new Mock<IProjectBrowserViewModel>(MockBehavior.Strict);
            survivingViewModel.SetupProperty(browser => browser.IsInspectionActive);
            survivingViewModel.SetupGet(browser => browser.InspectedNode).Returns((ProjectBrowserNodeViewModel)null);
            var initializationToken = CancellationToken.None;

            initializingViewModel.SetupGet(viewModel => viewModel.RootNodes).Returns(initializingRoots);
            initializingViewModel.SetupGet(viewModel => viewModel.AvailableElementTypes).Returns(EmptyElementTypes);
            initializingViewModel.SetupProperty(viewModel => viewModel.FilterText, string.Empty);
            initializingViewModel.SetupGet(viewModel => viewModel.SelectedElementTypes)
                .Returns(EmptyElementTypes);
            initializingViewModel.SetupGet(viewModel => viewModel.SelectedNode)
                .Returns((ProjectBrowserNodeViewModel)null);
            initializingViewModel.SetupGet(viewModel => viewModel.FilterPresentation)
                .Returns(inactiveFilterPresentation);
            initializingViewModel.SetupGet(viewModel => viewModel.IsLoaded).Returns(false);
            initializingViewModel.SetupGet(viewModel => viewModel.IsLoading).Returns(false);
            initializingViewModel.SetupGet(viewModel => viewModel.ErrorMessage).Returns(string.Empty);
            initializingViewModel.Setup(viewModel => viewModel.ClearFilter());
            initializingViewModel.Setup(
                viewModel => viewModel.ToggleElementTypeFilter(It.IsAny<Type>()));
            initializingViewModel
                .Setup(viewModel => viewModel.InitializeAsync(It.IsAny<CancellationToken>()))
                .Returns<CancellationToken>(token =>
                {
                    initializationToken = token;

                    return initialization.Task;
                });
            initializingViewModel
                .Setup(viewModel => viewModel.Dispose())
                .Callback(() => initialization.TrySetResult(false));
            survivingViewModel.SetupGet(viewModel => viewModel.RootNodes).Returns(survivingRoots);
            survivingViewModel.SetupGet(viewModel => viewModel.AvailableElementTypes).Returns(EmptyElementTypes);
            survivingViewModel.SetupProperty(viewModel => viewModel.FilterText, string.Empty);
            survivingViewModel.SetupGet(viewModel => viewModel.SelectedElementTypes)
                .Returns(EmptyElementTypes);
            survivingViewModel.SetupGet(viewModel => viewModel.SelectedNode).Returns(survivingNode);
            survivingViewModel.SetupGet(viewModel => viewModel.FilterPresentation)
                .Returns(inactiveFilterPresentation);
            survivingViewModel.SetupGet(viewModel => viewModel.IsLoaded).Returns(true);
            survivingViewModel.SetupGet(viewModel => viewModel.IsLoading).Returns(false);
            survivingViewModel.SetupGet(viewModel => viewModel.ErrorMessage).Returns(string.Empty);
            survivingViewModel.Setup(viewModel => viewModel.Dispose());
            survivingViewModel.Setup(viewModel => viewModel.ClearFilter());
            survivingViewModel.Setup(
                viewModel => viewModel.ToggleElementTypeFilter(It.IsAny<Type>()));
            var projectBrowserViewModels = new Queue<IProjectBrowserViewModel>(
                [initializingViewModel.Object, survivingViewModel.Object]);
            var composition = this.RegisterWorkspaceServices(
                3,
                _ => projectBrowserViewModels.Dequeue());
            survivingViewModel
                .Setup(viewModel => viewModel.SelectNode(survivingNode))
                .Callback(() => composition.Context.SelectedElement = survivingNode.SourceElement);

            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var initializingGroup = composition.Editor.Groups[0];
            var initializingTab = initializingGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");
            var survivingGroup = composition.Editor.Groups[1];
            await this.OpenProjectBrowserAsync(component, survivingGroup.Id);
            var survivingTab = survivingGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");

            await component.Find(
                    $"[data-testid='editor-workspace-tab-close'][data-tab-id='{initializingTab.Id}']")
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(initializationToken.CanBeCanceled, Is.False);
                    Assert.That(initializationToken.IsCancellationRequested, Is.False);
                    Assert.That(initializingRoots, Is.Empty);
                    initializingViewModel.Verify(viewModel => viewModel.Dispose(), Times.Once);
                    survivingViewModel.Verify(viewModel => viewModel.Dispose(), Times.Never);
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, survivingTab.Id),
                        Is.SameAs(survivingViewModel.Object));
                }
            });
        }

        [Test]
        public async Task VerifyClosingAllProjectBrowsersReleasesInstancesBeforeFreshOpen()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();
            var initialGroup = composition.Editor.Groups[0];

            await this.OpenProjectBrowserAsync(component, initialGroup.Id);
            await this.OpenProjectBrowserAsync(component, initialGroup.Id);

            var projectBrowserTabs = initialGroup.Tabs
                .Where(tab => tab.ViewTypeKey == "project-browser")
                .ToArray();

            foreach (var tab in projectBrowserTabs)
            {
                await component.Find(
                        $"[data-testid='editor-workspace-tab-close'][data-tab-id='{tab.Id}']")
                    .ClickAsync();
            }

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Editor.Groups.SelectMany(group => group.Tabs)
                        .Any(tab => tab.ViewTypeKey == "project-browser"), Is.False);

                    foreach (var projectBrowser in composition.ProjectBrowsers)
                    {
                        projectBrowser.Verify(viewModel => viewModel.Dispose(), Times.Once);
                    }
                }
            });

            var remainingGroup = composition.Editor.Groups[0];
            await this.OpenProjectBrowserAsync(component, remainingGroup.Id);

            await component.WaitForAssertionAsync(() =>
            {
                var newTab = remainingGroup.Tabs.Single(tab => tab.ViewTypeKey == "project-browser");

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(4));
                    Assert.That(composition.ProjectBrowsers.Take(3)
                        .Any(previous => ReferenceEquals(previous.Object, composition.ProjectBrowsers[3].Object)),
                        Is.False);
                    Assert.That(
                        GetRenderedProjectBrowserViewModel(component, newTab.Id),
                        Is.SameAs(composition.ProjectBrowsers[3].Object));
                }
            });
        }

        [Test]
        public async Task VerifyModellingDisposalReleasesAllSurvivingProjectBrowsersExactlyOnce()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            var component = this.Render<Modelling>();
            var groupId = composition.Editor.Groups[0].Id;

            await this.OpenProjectBrowserAsync(component, composition.Editor.Groups[1].Id);
            component.Instance.Dispose();
            component.Instance.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(2));
                composition.ProjectBrowsers[0].Verify(viewModel => viewModel.Dispose(), Times.Once);
                composition.ProjectBrowsers[1].Verify(viewModel => viewModel.Dispose(), Times.Once);
                Assert.That(
                    composition.Editor.TryOpenTab(
                        groupId,
                        "Disposed editor",
                        "placeholder",
                        out _),
                    Is.False);
                Assert.That(composition.Context, Is.SameAs(this.Services.GetRequiredService<IElementSelectionService>()));
            }
        }

        [Test]
        public void VerifyFailedProjectBrowserOpenDisposesCandidateWithoutOwnershipEntry()
        {
            var composition = this.RegisterWorkspaceServices(3);
            composition.Editor.Dispose();
            using var navigationViewModel = composition.Navigation;
            using var component = this.Render<Modelling>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Editor.Groups.SelectMany(group => group.Tabs), Is.Empty);
                Assert.That(composition.ProjectBrowsers, Has.Count.EqualTo(1));
                composition.ProjectBrowsers[0].Verify(viewModel => viewModel.Dispose(), Times.Once);
                Assert.That(component.FindAll("[data-testid='workspace-project-browser']"), Is.Empty);
                Assert.That(component.FindAll("[data-testid='workspace-project-browser-unavailable']"), Is.Empty);
            }

            component.Instance.Dispose();
            composition.ProjectBrowsers[0].Verify(viewModel => viewModel.Dispose(), Times.Once);
        }

        [Test]
        public async Task VerifyProjectBrowserSelectionFlowsToDetailsPanelThroughSharedContext()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.RenderWorkspaceLayoutWithModelling();

            Assert.That(component.FindAll(".mb-details-panel__empty"), Has.Count.EqualTo(1));

            await component.Find(".mb-project-browser-node__row").ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Context.SelectedElement,
                        Is.SameAs(composition.ProjectBrowserNodes[0].SourceElement));
                    Assert.That(component.FindAll(".mb-details-panel__empty"), Is.Empty);
                    Assert.That(component.FindAll("section[aria-label='Identity']"), Has.Count.EqualTo(1));
                }
            });
        }

        [Test]
        public async Task VerifyPropertiesFooterRevealsOnlyFocusedBrowserWithoutChangingSelectionOrFilters()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            var focusedGroup = composition.Editor.Groups[2];
            await this.OpenProjectBrowserAsync(modelling, focusedGroup.Id);
            composition.ProjectBrowsers[0].Object.FilterText = "first filter";
            composition.ProjectBrowsers[1].Object.FilterText = "target filter";
            var selected = new Namespace { ElementId = "canonical-details-selection" };
            await component.InvokeAsync(() => composition.Context.SelectedElement = selected);
            await component.InvokeAsync(component.FindComponent<WorkspaceShellComponent>().Instance.RevealRightPanel);

            await component.FindAll("button").Single(button => button.TextContent.Trim() == "Show in Browser").ClickAsync();

            composition.ProjectBrowsers[1].Verify(viewModel => viewModel.FocusElement(selected), Times.Once);
            composition.ProjectBrowsers[0].Verify(viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()), Times.Never);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Context.SelectedElement, Is.SameAs(selected));
                Assert.That(composition.Editor.FocusedGroup, Is.SameAs(focusedGroup));
                Assert.That(composition.ProjectBrowsers[0].Object.FilterText, Is.EqualTo("first filter"));
                Assert.That(composition.ProjectBrowsers[1].Object.FilterText, Is.EqualTo("target filter"));
                Assert.That(component.FindAll(".mb-workspace-shell__pane-button").Single(button => button.TextContent.Trim() == "Content")
                    .GetAttribute("aria-pressed"), Is.EqualTo("true"));
            }
            await component.InvokeAsync(modelling.Instance.Dispose);
            Assert.That(component.FindAll("button").Any(button => button.TextContent.Trim() == "Show in Browser"), Is.False);
        }

        [Test]
        public async Task VerifyUrlRestorationTargetsActiveProjectBrowserInFocusedGroup()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();
            var focusedGroup = composition.Editor.Groups[2];
            await this.OpenProjectBrowserAsync(component, focusedGroup.Id);
            composition.ProjectBrowsers[0].Object.FilterText = "first filter";
            composition.ProjectBrowsers[1].Object.FilterText = "target filter";
            var restoredElement = new Namespace { ElementId = "restored" };

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(restoredElement, null, true)));

            await component.WaitForAssertionAsync(() =>
            {
                composition.ProjectBrowsers[1].Verify(
                    viewModel => viewModel.FocusElement(restoredElement),
                    Times.Once);
                composition.ProjectBrowsers[0].Verify(
                    viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()),
                    Times.Never);
            });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.Editor.FocusedGroup, Is.SameAs(focusedGroup));
                Assert.That(focusedGroup.ActiveTab.ViewTypeKey, Is.EqualTo("project-browser"));
                Assert.That(composition.ProjectBrowsers[0].Object.FilterText, Is.EqualTo("first filter"));
                Assert.That(composition.ProjectBrowsers[1].Object.FilterText, Is.EqualTo("target filter"));
            }
        }

        [Test]
        public async Task VerifyUrlRestorationTargetsFirstProjectBrowserInFocusedGroup()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();
            var focusedGroup = composition.Editor.Groups[2];
            await this.OpenProjectBrowserAsync(component, focusedGroup.Id);
            var projectBrowserTab = focusedGroup.ActiveTab;
            await component.InvokeAsync(() => Assert.That(composition.Editor.ActivateTab(focusedGroup.Id,
                focusedGroup.Tabs.Single(tab => tab.ViewTypeKey == "general-view").Id), Is.True));
            var restoredElement = new Namespace { ElementId = "restored" };

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(restoredElement, null, true)));

            await component.WaitForAssertionAsync(() =>
            {
                composition.ProjectBrowsers[1].Verify(
                    viewModel => viewModel.FocusElement(restoredElement),
                    Times.Once);
                Assert.That(focusedGroup.ActiveTab, Is.SameAs(projectBrowserTab));
            });

            composition.ProjectBrowsers[0].Verify(
                viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()),
                Times.Never);
        }

        [Test]
        public async Task VerifyUrlRestorationTargetsFirstActiveProjectBrowserInWorkspaceOrder()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();
            var projectBrowserGroup = composition.Editor.Groups[0];
            var restoredElement = new Namespace { ElementId = "restored" };

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(restoredElement, null, true)));

            await component.WaitForAssertionAsync(() =>
            {
                composition.ProjectBrowsers[0].Verify(
                    viewModel => viewModel.FocusElement(restoredElement),
                    Times.Once);
                Assert.That(composition.Editor.FocusedGroup, Is.SameAs(projectBrowserGroup));
            });
        }

        [Test]
        public async Task VerifyUrlRestorationTargetsFirstProjectBrowserInWorkspaceOrder()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();
            var projectBrowserGroup = composition.Editor.Groups[0];
            var projectBrowserTab = projectBrowserGroup.ActiveTab;
            await component.InvokeAsync(() => Assert.That(composition.Editor.TryOpenTab(projectBrowserGroup.Id,
                "Existing editor", "placeholder", out _), Is.True));
            Assert.That(composition.Editor.FocusGroup(composition.Editor.Groups[2].Id), Is.True);
            var restoredElement = new Namespace { ElementId = "restored" };

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(restoredElement, null, true)));

            await component.WaitForAssertionAsync(() =>
            {
                composition.ProjectBrowsers[0].Verify(
                    viewModel => viewModel.FocusElement(restoredElement),
                    Times.Once);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Editor.FocusedGroup, Is.SameAs(projectBrowserGroup));
                    Assert.That(projectBrowserGroup.ActiveTab, Is.SameAs(projectBrowserTab));
                }
            });
        }

        [Test]
        public async Task VerifyUrlRestorationDoesNotCreateProjectBrowser()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            var initialGroup = composition.Editor.Groups[0];
            Assert.That(
                composition.Editor.TryOpenTab(initialGroup.Id, "Existing editor", "placeholder", out _),
                Is.True);
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(new Namespace { ElementId = "restored" }, null, true)));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(composition.ProjectBrowsers, Is.Empty);
                Assert.That(composition.Editor.Groups, Has.Count.EqualTo(1));
                Assert.That(initialGroup.Tabs, Has.Count.EqualTo(1));
                Assert.That(initialGroup.ActiveTab.ViewTypeKey, Is.EqualTo("placeholder"));
            }
        }

        [Test]
        public async Task VerifyApplicationUrlReconciliationDoesNotRetargetProjectBrowser()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();

            await component.InvokeAsync(() => restorations.OnNext(
                new WorkspaceUrlContextRestoration(
                    new Namespace { ElementId = "application-selection" },
                    null,
                    false)));

            composition.ProjectBrowsers[0].Verify(
                viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()),
                Times.Never);
        }

        [Test]
        public void VerifyDisposalStopsUrlRestorationFocus()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var restorations = new Subject<WorkspaceUrlContextRestoration>();
            var urlContext = CreateUrlContext(restorations);
            using var host = this.RenderModellingWithUrlContext(urlContext.Object);
            var component = host.FindComponent<Modelling>();

            component.Instance.Dispose();
            restorations.OnNext(new WorkspaceUrlContextRestoration(
                new Namespace { ElementId = "after-disposal" },
                null, true));

            composition.ProjectBrowsers[0].Verify(
                viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()),
                Times.Never);
        }

        [Test]
        public async Task VerifyNavigationCollapsePresentationUpdatesWorkspaceShell()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            using var component = this.RenderWorkspaceLayoutWithModelling();

            Assert.That(component.Find("section.mb-workspace-shell")
                .GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));

            await component.Find(".mb-navigation-rail__collapse-toggle").ClickAsync();
            var expandedAction = await component.FindComponent<BbPortalHost>()
                .WaitForElementsAsync("[role='menuitem']", 3);
            await expandedAction.Single(item => item.TextContent.Trim().Contains("Expanded", StringComparison.Ordinal))
                .ClickAsync();

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(composition.Navigation.PresentationMode,
                        Is.EqualTo(NavigationRailPresentationMode.Expanded));
                    Assert.That(component.Find("section.mb-workspace-shell")
                        .GetAttribute("data-navigation-collapsed"), Is.EqualTo("false"));
                }
            });
        }

        [Test]
        public async Task VerifyNavigationHoverDoesNotChangeShellWidthReservation()
        {
            var composition = this.RegisterWorkspaceServices(3);
            using var navigationViewModel = composition.Navigation;
            composition.Navigation.PresentationMode = NavigationRailPresentationMode.ExpandOnHover;
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var shell = component.Find("section.mb-workspace-shell");
            var editorWorkspace = component.FindComponent<EditorWorkspaceComponent>().Instance;

            await component.Find("nav.mb-navigation-rail").TriggerEventAsync("onmouseenter", new MouseEventArgs());

            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(shell.GetAttribute("data-navigation-collapsed"), Is.EqualTo("true"));
                    Assert.That(component.Find("nav.mb-navigation-rail").GetAttribute("data-overlay-expanded"),
                        Is.EqualTo("true"));
                    Assert.That(component.FindComponent<EditorWorkspaceComponent>().Instance, Is.SameAs(editorWorkspace));
                }
            });
        }

        [Test]
        public void VerifyWorkspaceStyleUsesViewportContainmentAndSemanticTokens()
        {
            var style = File.ReadAllText(Path.Combine(
                TestRepository.GetRootPath(),
                "Mycelium.Bloom",
                "Components",
                "Pages",
                "Workspace",
                "Modelling.razor.css"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(style, Does.Contain("height: 100%;"));
                Assert.That(style, Does.Contain("min-width: 0;"));
                Assert.That(style, Does.Contain("min-height: 0;"));
                Assert.That(style, Does.Contain("overflow: hidden;"));
                Assert.That(style, Does.Not.Contain("mb-workspace-shell"));
                Assert.That(style, Does.Not.Contain("mb-main-workspace__brand"));
                Assert.That(style, Does.Contain("var(--background)"));
                Assert.That(style, Does.Not.Match("#[0-9a-fA-F]{3,8}"));
                Assert.That(style, Does.Not.Contain("border-radius"));
            }
        }

        private IRenderedComponent<WorkspaceLayout> RenderWorkspaceLayoutWithModelling()
        {
            RenderFragment body = builder =>
            {
                builder.OpenComponent<Modelling>(0);
                builder.CloseComponent();
            };

            return this.Render<WorkspaceLayout>(parameters => parameters.Add(layout => layout.Body, body));
        }

        private IRenderedComponent<CascadingValue<IWorkspaceUrlContextService>> RenderModellingWithUrlContext(
            IWorkspaceUrlContextService urlContext)
        {
            RenderFragment childContent = builder =>
            {
                builder.OpenComponent<Modelling>(0);
                builder.CloseComponent();
            };

            return this.Render<CascadingValue<IWorkspaceUrlContextService>>(parameters => parameters
                .Add(host => host.Value, urlContext)
                .Add(host => host.IsFixed, true)
                .Add(host => host.ChildContent, childContent));
        }

        private static Mock<IWorkspaceUrlContextService> CreateUrlContext(
            IObservable<WorkspaceUrlContextRestoration> restorations)
        {
            var urlContext = new Mock<IWorkspaceUrlContextService>(MockBehavior.Strict);
            urlContext.SetupGet(service => service.Restorations).Returns(restorations);

            return urlContext;
        }

        private async Task OpenProjectBrowserAsync(IRenderedComponent<Modelling> component, Guid groupId)
        {
            await FindAddTabMenu(component, groupId).QuerySelector("button").ClickAsync();
            await this.FindPortalledMenuItem("Project Browser").ClickAsync();
        }

        private static IProjectBrowserViewModel GetRenderedProjectBrowserViewModel(
            IRenderedComponent<Modelling> component,
            Guid tabId)
        {
            return component.FindComponents<ProjectBrowserComponent>()
                .Single(browser => browser.Instance.AdditionalAttributes.TryGetValue("data-tab-id", out var value)
                                   && string.Equals(value?.ToString(), tabId.ToString(), StringComparison.Ordinal))
                .Instance.ViewModel;
        }

        private static IElement FindAddTabMenu(IRenderedComponent<Modelling> component, Guid groupId)
        {
            return component.FindAll("[data-testid='editor-workspace-add-tab-menu']")
                .Single(menu => menu.GetAttribute("data-group-id") == groupId.ToString());
        }

        private IElement FindPortalledMenuItem(string label)
        {
            return this.portalHost.WaitForElements("[role='menuitem']", 3)
                .Single(item => string.Equals(item.TextContent.Trim(), label, StringComparison.Ordinal));
        }

        [Test]
        public async Task VerifyOnlyFocusedBrowserFollowsInspectionWithoutChangingTabsOrOtherTree()
        {
            var target = ProjectBrowserNodeTestFactory.CreateElement<Namespace>("B", "Beta");
            var model = ProjectBrowserNodeTestFactory.CreateElement<Namespace>("A", "Alpha");
            BrowserAcceptanceModelTestFactory.Own<OwningMembership>(model, target);
            var browsers = new List<ProjectBrowserViewModel>();
            var composition = this.RegisterWorkspaceServices(3, context =>
            {
                var loader = new Mock<IModelLoaderService>();
                loader.Setup(service => service.LoadQuantitiesModel()).Returns(model);
                var browser = new ProjectBrowserViewModel(loader.Object, context);
                browsers.Add(browser);
                return browser;
            });
            using var component = this.RenderWorkspaceLayoutWithModelling();
            var modelling = component.FindComponent<Modelling>();
            await this.OpenProjectBrowserAsync(modelling, composition.Editor.Groups[1].Id);
            await component.WaitForStateAsync(() => browsers.Count == 2 && browsers.All(browser => browser.IsLoaded && !browser.IsLoading));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(browsers, Has.Count.EqualTo(2));
                Assert.That(browsers.All(browser => browser.IsLoaded), Is.True);
            }
            await component.InvokeAsync(() => composition.Editor.FocusGroup(composition.Editor.Groups[0].Id));
            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(browsers[0].IsInspectionActive, Is.True);
                    Assert.That(browsers[1].IsInspectionActive, Is.False);
                }
            });
            browsers[0].SelectNode(browsers[0].RootNodes[0]);
            var otherSelection = browsers[1].SelectedNode;
            var otherExpansion = browsers[1].RootNodes[0].IsExpanded;
            var tabs = composition.Editor.Groups.Select(group => group.ActiveTab).ToArray();
            await component.InvokeAsync(() => composition.Context.InspectedElement = target);
            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(browsers[0].InspectedNode?.SourceElement, Is.SameAs(target));
                    Assert.That(browsers[1].InspectedNode, Is.Null);
                    Assert.That(browsers[1].SelectedNode, Is.SameAs(otherSelection));
                    Assert.That(browsers[1].RootNodes[0].IsExpanded, Is.EqualTo(otherExpansion));
                    Assert.That(composition.Editor.Groups.Select(group => group.ActiveTab), Is.EqualTo(tabs));
                    Assert.That(composition.Context.SelectedElement, Is.SameAs(model));
                }
            });
            await component.InvokeAsync(() => composition.Editor.FocusGroup(composition.Editor.Groups[1].Id));
            await component.WaitForAssertionAsync(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(browsers[0].InspectedNode, Is.Null);
                    Assert.That(browsers[1].InspectedNode?.SourceElement, Is.SameAs(target));
                    Assert.That(composition.Context.SelectedElement, Is.SameAs(model));
                }
            });
        }

        private (
            WorkspaceEditorViewModel Editor,
            NavigationRailViewModel Navigation,
            List<Mock<IProjectBrowserViewModel>> ProjectBrowsers,
            ContextAwareService Context,
            List<ProjectBrowserNodeViewModel> ProjectBrowserNodes) RegisterWorkspaceServices(
            int maximumGroupCount,
            Func<ContextAwareService, IProjectBrowserViewModel> createProjectBrowserViewModel = null,
            IGeneralViewProjector generalViewProjector = null, Func<DiagramProjection, IDiagramViewModel> createDiagram = null,
            bool development = true, bool modelLoaded = true)
        {
            var context = new ContextAwareService();
            var editorViewModel = new WorkspaceEditorViewModel(
                Options.Create(new WorkspaceEditorOptions { MaximumGroupCount = maximumGroupCount }));
            var navigationViewModel = new NavigationRailViewModel(
                context,
                new NavigationRailItemProvider());
            var projectBrowserViewModels = new List<Mock<IProjectBrowserViewModel>>();
            var projectBrowserNodes = new List<ProjectBrowserNodeViewModel>();
            using var filterPresentationOwner = new ProjectBrowserViewModel(
                new Mock<IModelLoaderService>(MockBehavior.Strict).Object,
                context);
            var inactiveFilterPresentation = filterPresentationOwner.FilterPresentation;

            this.Services.AddScoped<Func<IProjectBrowserViewModel>>(_ =>
                () =>
                {
                    if (createProjectBrowserViewModel != null)
                    {
                        return createProjectBrowserViewModel(context);
                    }

                    var instanceNumber = projectBrowserViewModels.Count + 1;
                    var projectBrowserNode = ProjectBrowserNodeTestFactory.CreateNamespaceNode(
                        $"project-root-{instanceNumber}",
                        $"Project root {instanceNumber}");
                    var mutableRootNodes = new ObservableCollection<ProjectBrowserNodeViewModel>
                    {
                        projectBrowserNode
                    };
                    var rootNodes = new ReadOnlyObservableCollection<ProjectBrowserNodeViewModel>(mutableRootNodes);
                    var projectBrowserViewModel = new Mock<IProjectBrowserViewModel>(MockBehavior.Strict);
                    projectBrowserViewModel.SetupProperty(browser => browser.IsInspectionActive);
                    projectBrowserViewModel.SetupGet(browser => browser.InspectedNode).Returns((ProjectBrowserNodeViewModel)null);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.RootNodes).Returns(rootNodes);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.AvailableElementTypes)
                        .Returns(EmptyElementTypes);
                    projectBrowserViewModel.SetupProperty(viewModel => viewModel.FilterText, string.Empty);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.SelectedElementTypes)
                        .Returns(EmptyElementTypes);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.SelectedNode)
                        .Returns(projectBrowserNode);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.FilterPresentation)
                        .Returns(inactiveFilterPresentation);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.IsLoaded).Returns(modelLoaded);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.IsLoading).Returns(false);
                    projectBrowserViewModel.SetupGet(viewModel => viewModel.ErrorMessage).Returns(string.Empty);
                    projectBrowserViewModel.Setup(viewModel => viewModel.Dispose());
                    projectBrowserViewModel.Setup(viewModel => viewModel.ClearFilter());
                    projectBrowserViewModel.Setup(
                        viewModel => viewModel.ToggleElementTypeFilter(It.IsAny<Type>()));
                    projectBrowserViewModel.Setup(viewModel => viewModel.FocusElement(It.IsAny<SysML2Element>()));
                    projectBrowserViewModel
                        .Setup(viewModel => viewModel.SelectNode(projectBrowserNode))
                        .Callback(() => context.SelectedElement = projectBrowserNode.SourceElement);
                    projectBrowserViewModels.Add(projectBrowserViewModel);
                    projectBrowserNodes.Add(projectBrowserNode);

                    return projectBrowserViewModel.Object;
                });

            this.Services.AddScoped<Func<IWorkspaceEditorViewModel>>(_ => () => editorViewModel);
            this.Services.AddScoped<Func<INavigationRailViewModel>>(_ => () => navigationViewModel);
            this.Services.AddSingleton<IContextAwareService>(context);
            this.Services.AddSingleton<IElementSelectionService>(context);
            var environment = new Mock<IHostEnvironment>(MockBehavior.Strict);
            environment.SetupGet(value => value.EnvironmentName).Returns(development ? Environments.Development : Environments.Production);
            this.Services.AddSingleton(environment.Object);
            this.JSInterop.SetupModule("./Components/UI/Organisms/Diagram/DiagramCanvas.razor.js").SetupVoid("ensureDiagramAssets").SetVoidResult();
            this.Services.AddScoped<System.Func<IDetailsPanelViewModel>>(provider =>
                () => ActivatorUtilities.CreateInstance<DetailsPanelViewModel>(provider));
            var elementIdResolver = new Mock<IElementIdResolver>(MockBehavior.Strict);
            elementIdResolver
                .Setup(resolver => resolver.ResolveAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()))
                .Returns((string elementId, CancellationToken _) =>
                    ValueTask.FromResult(
                        string.Equals(
                            context.SelectedElement?.ElementId,
                            elementId,
                            StringComparison.Ordinal)
                            ? context.SelectedElement
                            : null));
            this.Services.AddSingleton(elementIdResolver.Object);
            this.Services.AddScoped<Func<IWorkspaceUrlContextService>>(serviceProvider =>
                () => new WorkspaceUrlContextService(
                    serviceProvider.GetRequiredService<NavigationManager>(),
                    elementIdResolver.Object,
                    context,
                    NullLogger<WorkspaceUrlContextService>.Instance));
            if (generalViewProjector is not null)
            {
                this.Services.AddSingleton(generalViewProjector);
            }

            if (createDiagram is not null)
            {
                this.Services.AddSingleton(createDiagram);
            }

            this.SetRendererInfo(new RendererInfo("Static", false));
            this.portalHost = this.Render<BbPortalHost>();

            return (
                editorViewModel,
                navigationViewModel,
                projectBrowserViewModels,
                context,
                projectBrowserNodes);
        }
    }
}
