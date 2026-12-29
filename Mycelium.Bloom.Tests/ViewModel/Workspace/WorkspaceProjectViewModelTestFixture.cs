// ------------------------------------------------------------------------------------------------
// <copyright file="WorkspaceProjectViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel.Workspace
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Reactive.Threading.Tasks;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Logging.Testing;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Context;
    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Core.Selection;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.Bloom.ViewModel.Diagram;
    using Mycelium.Bloom.ViewModel.ProjectBrowser;
    using Mycelium.Bloom.ViewModel.Workspace;
    using Mycelium.SDK.REST;

    using SysML2.NET.Dal;

    using SySML2.NET.REST;

    using Organization = Mycelium.SDK.POCO.Organization;
    using Project = SysML2.NET.PSM.DTO.Project;

    [TestFixture]
    public sealed class WorkspaceProjectViewModelTestFixture
    {
        private Mock<ISessionService> sessionService;

        private Mock<IOrganizationContextService> organizationService;

        private FakeLogger<WorkspaceProjectViewModel> logger;

        private Project project;

        private Organization organization;

        private Mock<ISessionContext> sessionContext;

        private ContextAwareService selection;

        private WorkspaceProjectViewModel viewModel;

        [SetUp]
        public void SetUp()
        {
            this.project = new Project { DefaultBranch = Guid.Parse("73c4faaf-3bfc-407d-b503-cb8eb2a6482e"), Id = Guid.Parse("c6c37643-e6fc-4ed1-82fb-31ab57715af3"), Name = "Spacecraft Mission" };
            this.organization = new Organization { Id = Guid.Parse("5cb35abb-552d-427f-8870-e5feb183c7f7"), Name = "Orbital Systems" };
            this.sessionService = new Mock<ISessionService>(MockBehavior.Strict);
            this.selection = new ContextAwareService();
            this.sessionContext = TransactionSession.ConfigureModel(this.sessionService, new Assembler());
            this.sessionService.SetupGet(service => service.ServerAddress).Returns(new Uri("https://fabric.example.org"));
            this.sessionService.Setup(service => service.GetProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(SessionErrors.ProjectNotFound());
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.project);
            this.organizationService = new Mock<IOrganizationContextService>(MockBehavior.Strict);
            this.organizationService.Setup(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Error.NotFound(ErrorCodes.NotFound, "The organization does not exist."));
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationContext(null, this.organization, null));
            this.logger = new FakeLogger<WorkspaceProjectViewModel>();
            this.viewModel = new WorkspaceProjectViewModel(this.sessionService.Object, this.organizationService.Object, this.selection, this.logger);
        }

        [TearDown]
        public void TearDown()
        {
            this.viewModel.Dispose();
            this.selection.Dispose();
        }

        [Test]
        public async Task VerifyEqualAddressesReuseThePendingAndCompletedOpeningUntilClose()
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            var pending = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = CancellationToken.None;
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()))
                .Returns((Guid _, CancellationToken cancellation) =>
                {
                    token = cancellation;
                    return pending.Task;
                });

            var first = this.viewModel.Open.Execute(address).ToTask();
            var repeated = this.viewModel.Open.Execute(address with { }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(token.IsCancellationRequested, Is.False);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Once);
            }

            pending.SetResult(this.project);
            await Task.WhenAll(first, repeated);
            await this.viewModel.Open.Execute(address with { }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.SameAs(this.organization));
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Once);
                this.organizationService.Verify(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>()), Times.Once);
            }

            this.viewModel.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
            }

            await this.viewModel.Open.Execute(address).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [Test]
        public async Task VerifyChangingOnlyTheOrganizationReopensTheProjectAndRemovingTheProjectClearsIt()
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            await this.viewModel.Open.Execute(address).ToTask();
            Assert.That(this.viewModel.Organization, Is.SameAs(this.organization));

            await this.viewModel.Open.Execute(address with { Organization = null }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()), Times.Exactly(2));
            }

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(null, null)).ToTask();
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(null, null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
                this.sessionService.Verify(service => service.GetProjectAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyReturningToTheFirstAddressRejectsBothSupersededResponses(bool throws)
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), null);
            var other = Guid.Parse("245110a5-7999-4836-ad9b-253b4c6ff6ce");
            var original = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var intermediate = new TaskCompletionSource<ErrorOr<Project>>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.sessionService.SetupSequence(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).Returns(original.Task).ReturnsAsync(this.project);
            this.sessionService.Setup(service => service.GetProjectAsync(other, It.IsAny<CancellationToken>())).Returns(intermediate.Task);

            var first = this.viewModel.Open.Execute(address).ToTask();
            var second = this.viewModel.Open.Execute(new WorkspaceProjectAddress(other.ToString(), null)).ToTask();
            await this.viewModel.Open.Execute(address with { }).ToTask();
            Assert.That(this.viewModel.Project, Is.SameAs(this.project));

            if (throws)
            {
                intermediate.SetException(new InvalidOperationException());
            }
            else
            {
                intermediate.SetResult(SessionErrors.Unavailable());
            }

            await second;
            original.SetResult(new Project { Id = this.project.Id, Name = "Earlier reading" });
            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
                Assert.That(this.logger.Collector.Count, Is.Zero);
                this.sessionService.Verify(service => service.GetProjectAsync(this.project.Id, It.Is<CancellationToken>(token => token.IsCancellationRequested)), Times.Once);
                this.sessionService.Verify(service => service.GetProjectAsync(other, It.Is<CancellationToken>(token => token.IsCancellationRequested)), Times.Once);
            }
        }

        [Test]
        public async Task VerifyClosingWhenTheOrganizationIsPublishedClearsTheWholeOpening()
        {
            var observed = false;
            this.viewModel.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(WorkspaceProjectViewModel.Organization) && this.viewModel.Organization is not null)
                {
                    observed = true;
                    this.viewModel.Close();
                }
            };

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(observed, Is.True);
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.OrganizationPath, Is.Null);
            }
        }

        [TestCase("orbital-systems", true, 1)]
        [TestCase("unknown-organization", false, 1)]
        [TestCase("", false, 0)]
        [TestCase(" ", false, 0)]
        public async Task VerifyTheProjectIsOpenedWithTheOrganizationItWasOpenedFrom(string organizationSlug, bool hasOrganization, int organizationReads)
        {
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), organizationSlug)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                this.organizationService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Exactly(organizationReads));
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.Project, Is.SameAs(this.project));
                Assert.That(this.viewModel.Organization, Is.SameAs(hasOrganization ? this.organization : null));
                Assert.That(this.viewModel.OrganizationPath, Is.EqualTo(hasOrganization ? "organizations/orbital-systems" : null));
                Assert.That(this.viewModel.IsNotFound, Is.False);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [TestCase(null, false)]
        [TestCase("not-a-project", true)]
        [TestCase("6f1d2c3a-0b4e-4c1a-9a51-6d2e8f0a1c01", true)]
        public async Task VerifyAnAddressWithoutAKnownProjectOpensNothing(string projectValue, bool isNotFound)
        {
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(projectValue, "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.IsNotFound, Is.EqualTo(isNotFound));
                Assert.That(this.viewModel.LeavePath, Is.Null);
                this.organizationService.Verify(service => service.GetOrganizationContextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyTheStartPageKeepsTheProjectAndOrganizationWhenNoConnectionIsOpen()
        {
            this.sessionService.SetupGet(service => service.ServerAddress).Returns((Uri)null);

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.LeavePath, Is.EqualTo($"/?returnProject={this.project.Id}&returnOrganization=orbital-systems"));
                Assert.That(this.viewModel.Project, Is.Null);
            }
        }

        [TestCase(false, false, "Error")]
        [TestCase(true, true, null)]
        public async Task VerifyAServerThatCannotBeReachedLeavesForTheErrorPageAndARefusedProjectIsNotFound(bool refused, bool isNotFound, string leavePath)
        {
            var error = refused ? Error.Forbidden(ErrorCodes.Forbidden, "Refused.") : SessionErrors.Unavailable();
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(error);

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Has.Count.EqualTo(1));
                Assert.That(this.viewModel.IsNotFound, Is.EqualTo(isNotFound));
                Assert.That(this.viewModel.LeavePath, Is.EqualTo(leavePath));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyALaterOpeningReplacesTheFirstAndIsStoppedByCloseOrDisposal(bool disposes)
        {
            var other = new Project { Id = Guid.NewGuid(), Name = "Lunar Lander" };
            var firstAnswer = new TaskCompletionSource<ErrorOr<Project>>();
            var secondAnswer = new TaskCompletionSource<ErrorOr<Project>>();
            this.sessionService.Setup(service => service.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).Returns(firstAnswer.Task);
            this.sessionService.Setup(service => service.GetProjectAsync(other.Id, It.IsAny<CancellationToken>())).Returns(secondAnswer.Task);

            var first = this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();
            var second = this.viewModel.Open.Execute(new WorkspaceProjectAddress(other.Id.ToString(), null)).ToTask();
            firstAnswer.SetResult(this.project);
            await first;

            if (disposes)
            {
                this.viewModel.Dispose();
            }
            else
            {
                this.viewModel.Close();
            }

            secondAnswer.SetResult(other);
            await second;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [Test]
        public async Task VerifyClosingWhileTheOrganizationIsReadLeavesNothingBehind()
        {
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ReturnsAsync(() =>
            {
                this.viewModel.Close();
                return new OrganizationContext(null, this.organization, null);
            });

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems")).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.Organization, Is.Null);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyConnectionReplacementCannotPublishAnEarlierOpening(bool replaceBeforeLoad)
        {
            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), null);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (replaceBeforeLoad)
            {
                this.sessionService.Setup(session => session.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>()))
                    .Returns(async () =>
                    {
                        entered.SetResult();
                        await resume.Task;
                        return this.project;
                    });
            }
            else
            {
                this.sessionContext.SetupGet(context => context.CurrentBranch).Returns((this.project.Id, this.project.DefaultBranch));
                this.sessionContext.Setup(context => context.LoadBranchHead(this.project.Id, this.project.DefaultBranch, It.IsAny<CancellationToken>()))
                    .Returns(() =>
                    {
                        entered.SetResult();
                        return resume.Task;
                    });
            }

            var opening = this.viewModel.Open.Execute(address).ToTask();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            this.sessionContext.SetupGet(context => context.Client).Returns(Mock.Of<IPsmApiClient>());
            resume.SetResult();
            await opening;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.ModelRoots, Is.Null);
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.LeavePath, Is.EqualTo("Error"));
                Assert.That(this.viewModel.IsCurrent(this.sessionContext.Object), Is.False);
                this.sessionContext.Verify(context => context.LoadBranchHead(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                    replaceBeforeLoad ? Times.Never() : Times.Once());
            }

            this.sessionContext = TransactionSession.ConfigureModel(this.sessionService, new Assembler());
            this.sessionService.Setup(session => session.GetProjectAsync(this.project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(this.project);
            await this.viewModel.Open.Execute(address).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsCurrent(this.sessionContext.Object), Is.True);
                Assert.That(this.viewModel.ModelRoots, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifySupersededBranchRetrievalCannotChangeTheNewModel(bool throws)
        {
            var next = new Project { Id = Guid.Parse("115ba3e2-2477-43cb-bd2e-7de619f299df"), DefaultBranch = this.project.DefaultBranch };
            this.sessionService.Setup(session => session.GetProjectAsync(next.Id, It.IsAny<CancellationToken>())).ReturnsAsync(next);
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.sessionContext.Setup(context => context.LoadBranchHead(this.project.Id, this.project.DefaultBranch, It.IsAny<CancellationToken>()))
                .Returns((Guid _, Guid _, CancellationToken token) =>
                {
                    started.SetResult(token);
                    return pending.Task;
                });

            var first = this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();
            var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(next.Id.ToString(), null)).ToTask();
            var current = this.viewModel.ModelRoots;
            if (throws)
            {
                pending.SetException(new InvalidOperationException());
            }
            else
            {
                pending.SetResult();
            }

            await first;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(token.IsCancellationRequested, Is.True);
                Assert.That(this.viewModel.Project, Is.SameAs(next));
                Assert.That(this.viewModel.ModelRoots, Is.SameAs(current));
                Assert.That(this.viewModel.IsCurrent(this.sessionContext.Object), Is.True);
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }

        [Test]
        public async Task VerifyLoadCompletingWithoutTheRequestedBranchCannotAuthorizeAnEdit()
        {
            this.sessionContext.Setup(context => context.LoadBranchHead(this.project.Id, this.project.DefaultBranch, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            this.sessionContext.SetupGet(context => context.CurrentBranch).Returns((this.project.Id, Guid.Empty));

            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.IsCurrent(this.sessionContext.Object), Is.False);
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.ModelRoots, Is.Null);
                Assert.That(this.viewModel.LeavePath, Is.EqualTo("Error"));
            }
        }

        [Test]
        public async Task VerifyInvalidBranchIsNotAnEmptyProject()
        {
            this.project.DefaultBranch = Guid.Empty;
            await this.viewModel.Open.Execute(new WorkspaceProjectAddress(this.project.Id.ToString(), null)).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.ModelRoots, Is.Null);
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.LeavePath, Is.EqualTo("Error"));
                this.sessionContext.Verify(context => context.LoadBranchHead(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
            }
        }

        [Test]
        public async Task VerifyServerModelIsSharedAcrossConsumersAndRetiredOnReplacement()
        {
            var projectId = this.project.Id;
            var branch = this.project.DefaultBranch;
            var empty = Guid.Parse("a34458f3-52cf-486b-8709-813b040ed94a");
            var failed = Guid.Parse("be4e046f-e930-41aa-8d55-aaa05a988b63");
            var commit = Guid.Parse("0aa9018c-5f27-48a3-a3ff-481f6e18b887");
            var requests = new List<string>();
            var posts = 0;

            Task<HttpResponseMessage> Respond(HttpRequestMessage request, CancellationToken token)
            {
                var uri = request.RequestUri;
                requests.Add(uri.PathAndQuery);
                var path = uri.AbsolutePath;
                if (request.Method == HttpMethod.Post)
                {
                    posts++;
                    return Json($$$"""{"@type":"Commit","@id":"{{{commit}}}"}""");
                }

                if (path == "/projects")
                {
                    return Json("[]");
                }

                if (path == $"/projects/{projectId}/branches/{branch}")
                {
                    return Json($$$"""{"@type":"Branch","@id":"{{{branch}}}","head":{"@id":"{{{commit}}}"}}""");
                }

                if (path == $"/projects/{empty}/branches/{branch}")
                {
                    return Json($$$"""{"@type":"Branch","@id":"{{{branch}}}","head":null}""");
                }

                if (path == $"/projects/{failed}/branches/{branch}")
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
                }

                if (path == $"/projects/{projectId}/commits/{commit}/elements")
                {
                    if (uri.Query.Length != 0)
                    {
                        return Json("""[{"@type":"Package","@id":"44a788ca-768f-4ec1-ab32-df381801ea2a","elementId":"second","declaredName":"Second"}]""");
                    }

                    const string elements = """
                        [
                          {"@type":"Package","@id":"1aa788ca-768f-4ec1-ab32-df381801ea2a","elementId":"first","declaredName":"First",
                           "ownedRelationship":[{"@id":"701d8e60-4a2d-47f3-807e-608e3823ba69"}]},
                          {"@type":"OwningMembership","@id":"701d8e60-4a2d-47f3-807e-608e3823ba69","elementId":"membership",
                           "owningRelatedElement":{"@id":"1aa788ca-768f-4ec1-ab32-df381801ea2a"},
                           "ownedRelatedElement":[{"@id":"71450448-1a2e-4014-930b-241ec8729de9"}]},
                          {"@type":"Package","@id":"71450448-1a2e-4014-930b-241ec8729de9","elementId":"child","declaredName":"Child",
                           "owningRelationship":{"@id":"701d8e60-4a2d-47f3-807e-608e3823ba69"}}
                        ]
                        """;
                    var response = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(elements, Encoding.UTF8, "application/json")
                    };
                    response.Headers.Add("Link", $"<{uri}?page%5Bafter%5D=next>; rel=\"next\"");
                    return Task.FromResult(response);
                }

                return Json($$$"""{"@type":"Project","@id":"{{{uri.Segments[^1]}}}","defaultBranch":{"@id":"{{{branch}}}"}}""");
            }

            await using var provider = TransactionSession.CreateProvider(Respond);
            await using var scope = provider.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var session = services.GetRequiredService<ISessionService>();
            var workspace = services.GetRequiredService<IWorkspaceProjectViewModel>();
            var resolver = services.GetRequiredService<IElementIdResolver>();
            var sharedSelection = services.GetRequiredService<IElementSelectionService>();
            var transactions = services.GetRequiredService<ITransactionService>();
            var address = new WorkspaceProjectAddress(projectId.ToString(), null);
            var connection = await session.OpenAsync(new Uri("https://fabric.example.org"));
            Assert.That(connection.IsError, Is.False);

            await workspace.Open.Execute(address).ToTask();
            await workspace.Open.Execute(address with { }).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(workspace.Errors, Is.Empty);
                Assert.That(workspace.ModelRoots, Has.Count.EqualTo(2));
                Assert.That(session.CurrentCommit, Is.EqualTo((projectId, commit)));
                Assert.That(requests, Has.Count.EqualTo(5));
                Assert.That(Uri.UnescapeDataString(requests[^1]), Does.Contain("page[after]=next"));
            }

            var canonical = await resolver.ResolveAsync("second", CancellationToken.None);
            var child = await resolver.ResolveAsync("child", CancellationToken.None);
            var createBrowser = services.GetRequiredService<Func<IProjectBrowserViewModel>>();
            using var first = createBrowser();
            using var second = createBrowser();
            await first.InitializeAsync(CancellationToken.None);
            await second.InitializeAsync(CancellationToken.None);
            var projector = services.GetRequiredService<IGeneralViewProjector>();
            var diagram = projector.CreateOverviewForRoots(workspace.ModelRoots);
            sharedSelection.SelectedElement = canonical;
            sharedSelection.InspectedElement = workspace.ModelRoots[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(canonical, Is.SameAs(workspace.ModelRoots[1]));
                Assert.That(first.RootNodes, Has.Count.EqualTo(2));
                Assert.That(second.RootNodes, Has.Count.EqualTo(2));
                Assert.That(diagram.Nodes, Has.Length.EqualTo(3));
                Assert.That(child, Is.SameAs(workspace.ModelRoots[0].ownedElement.Single()));
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.RootNodes[1].SourceElement, Is.SameAs(canonical));
                Assert.That(second.RootNodes[1].SourceElement, Is.SameAs(canonical));
                Assert.That(first.RootNodes[1], Is.Not.SameAs(second.RootNodes[1]));
                Assert.That(diagram.Nodes.Single(node => node.Occurrence.Element.ElementId == "second").Occurrence.Element, Is.SameAs(canonical));
                Assert.That(requests, Has.Count.EqualTo(5));
            }

            await workspace.Open.Execute(new WorkspaceProjectAddress(empty.ToString(), null)).ToTask();
            using var emptyBrowser = createBrowser();
            var initialized = await emptyBrowser.InitializeAsync(CancellationToken.None);
            var missing = await resolver.ResolveAsync("second", CancellationToken.None);
            var changes = new ChangeSet();
            changes.Put(new SysML2.NET.Core.DTO.Kernel.Packages.Package { Id = projectId, ElementId = "new" });
            var accepted = await transactions.SubmitAsync(changes, "First commit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(workspace.ModelRoots, Is.Empty);
                Assert.That(workspace.Project.Id, Is.EqualTo(empty));
                Assert.That(session.CurrentCommit, Is.Null);
                Assert.That(sharedSelection.SelectedElement, Is.Null);
                Assert.That(sharedSelection.InspectedElement, Is.Null);
                Assert.That(initialized, Is.True);
                Assert.That(emptyBrowser.RootNodes, Is.Empty);
                Assert.That(projector.CreateOverviewForRoots(workspace.ModelRoots).Nodes, Is.Empty);
                Assert.That(missing, Is.Null);
                Assert.That(accepted.IsError, Is.False);
                Assert.That(requests[^1], Does.StartWith($"/projects/{empty}/commits").And.Contain(branch.ToString()));
                Assert.That(posts, Is.EqualTo(1));
            }

            await workspace.Open.Execute(new WorkspaceProjectAddress(failed.ToString(), null)).ToTask();
            var rejected = await transactions.SubmitAsync(changes, "Retired");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(workspace.Project, Is.Null);
                Assert.That(workspace.ModelRoots, Is.Null);
                Assert.That(workspace.LeavePath, Is.EqualTo("Error"));
                Assert.That(workspace.Errors, Is.Not.Empty);
                Assert.That(rejected.IsError, Is.True);
                Assert.That(posts, Is.EqualTo(1));
            }

            await workspace.Open.Execute(address).ToTask();
            var beforeReconnect = workspace.ModelRoots;
            var reconnected = await session.OpenAsync(new Uri("https://fabric.example.org"));
            Assert.That(reconnected.IsError, Is.False);
            var retired = await resolver.ResolveAsync("second", CancellationToken.None);
            await workspace.Open.Execute(address).ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(retired, Is.Null);
                Assert.That(workspace.ModelRoots, Has.Count.EqualTo(2));
                Assert.That(workspace.ModelRoots, Is.Not.SameAs(beforeReconnect));
            }

            workspace.Close();
            var closed = await transactions.SubmitAsync(changes, "Closed");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(closed.IsError, Is.True);
                Assert.That(workspace.ModelRoots, Is.Null);
                Assert.That(posts, Is.EqualTo(1));
            }
        }

        private static Task<HttpResponseMessage> Json(string body) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        });

        [Test]
        public async Task VerifyAnUnexpectedFailureLeavesForTheErrorPageAndCloseForgetsIt()
        {
            var failure = new InvalidOperationException();
            this.organizationService.Setup(service => service.GetOrganizationContextAsync("orbital-systems", It.IsAny<CancellationToken>())).ThrowsAsync(failure);

            var address = new WorkspaceProjectAddress(this.project.Id.ToString(), "orbital-systems");
            await this.viewModel.Open.Execute(address).ToTask();
            await this.viewModel.Open.Execute(address with { }).ToTask();

            Assert.That(this.logger.Collector.Count, Is.EqualTo(1));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.logger.LatestRecord.Level, Is.EqualTo(LogLevel.Error));
                Assert.That(this.logger.LatestRecord.Exception, Is.SameAs(failure));
                Assert.That(this.viewModel.Errors[0].Code, Is.EqualTo(ErrorCodes.Unavailable));
                Assert.That(this.viewModel.Project, Is.Null);
                Assert.That(this.viewModel.LeavePath, Is.EqualTo("Error"));
            }

            this.viewModel.Close();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(this.viewModel.Errors, Is.Empty);
                Assert.That(this.viewModel.LeavePath, Is.Null);
            }
        }
    }
}
