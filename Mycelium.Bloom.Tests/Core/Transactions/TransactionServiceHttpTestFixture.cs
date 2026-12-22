// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionServiceHttpTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.Core.Transactions
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;
    using Moq.Protected;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Extensions;
    using Mycelium.SDK.REST;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;
    using DtoNamespace = SysML2.NET.Core.DTO.Root.Namespaces.Namespace;
    using IRequest = SysML2.NET.PSM.DTO.IRequest;

    [TestFixture]
    public sealed class TransactionServiceHttpTestFixture
    {
        private static readonly Uri Server = new("https://model.example/api");
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private ServiceProvider provider;
        private AsyncServiceScope scope;
        private ISessionService session;
        private ITransactionService transactions;
        private Guid project;
        private Guid branch;
        private Guid commit;
        private Guid deleted;
        private ChangeSet changes;
        private TaskCompletionSource<HttpResponseMessage> response;
        private TaskCompletionSource<CancellationToken> posted;
        private string body;
        private Uri destination;
        private int posts;

        [SetUp]
        public async Task SetUp()
        {
            this.project = Guid.NewGuid();
            this.branch = Guid.NewGuid();
            this.commit = Guid.NewGuid();
            this.deleted = Guid.NewGuid();
            this.changes = new ChangeSet();
            this.changes.Delete(this.deleted);
            this.posts = 0;
            this.response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            this.posted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
            handler.Protected().Setup("Dispose", ItExpr.IsAny<bool>());
            handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
                .Returns((HttpRequestMessage request, CancellationToken token) => this.RespondAsync(request, token));
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string> { ["ServerConnection:RequestTimeout"] = "00:00:30" }).Build();
            var services = new ServiceCollection();
            services.AddSessionServices(configuration);
            services.AddHttpClient(nameof(Session)).ConfigurePrimaryHttpMessageHandler(() => handler.Object);
            services.AddApplicationServices();
            this.provider = services.BuildServiceProvider(validateScopes: true);
            this.scope = this.provider.CreateAsyncScope();
            this.session = this.scope.ServiceProvider.GetRequiredService<ISessionService>();
            this.transactions = this.scope.ServiceProvider.GetRequiredService<ITransactionService>();
            await this.OpenAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            this.response.TrySetCanceled();
            await this.scope.DisposeAsync();
            await this.provider.DisposeAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncUsesLoadedBranchAndPreservesResponseDuringRetirement(bool rejected)
        {
            await this.LoadAsync(this.branch);
            Assert.That(this.session.CurrentCommit, Is.Null);
            var pending = this.transactions.SubmitAsync(this.changes, "Delete element");
            var postToken = await this.posted.Task.WaitAsync(Deadline);
            var queued = this.transactions.SubmitAsync(this.changes, "Queued");
            this.session.Close();
            var reopening = this.session.OpenAsync(Server);

            Assert.That(postToken.IsCancellationRequested, Is.False);
            this.response.SetResult(rejected
                ? Json(HttpStatusCode.Conflict, """{"@type":"Error","description":"The branch changed."}""")
                : this.Confirmed());
            var result = await pending.WaitAsync(Deadline);
            var retired = await queued.WaitAsync(Deadline);
            var reopened = await reopening.WaitAsync(Deadline);

            Assert.That(result.IsError, Is.EqualTo(rejected));
            if (rejected)
            {
                Assert.That(result.FirstError.Description, Is.EqualTo("The branch changed."));
            }
            else
            {
                Assert.That(result.Value.Id, Is.EqualTo(this.commit));
            }

            using var json = JsonDocument.Parse(this.body);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(retired.IsError, Is.True);
                Assert.That(reopened.IsError, Is.False);
                Assert.That(this.destination.AbsolutePath, Is.EqualTo($"/api/projects/{this.project}/commits"));
                Assert.That(this.destination.Query, Is.EqualTo($"?branchId={this.branch}"));
                Assert.That(json.RootElement.GetProperty("change").GetArrayLength(), Is.EqualTo(1));
                Assert.That(json.RootElement.GetProperty("change")[0].GetProperty("identity").GetProperty("@id").GetGuid(), Is.EqualTo(this.deleted));
                Assert.That(this.changes.Count, Is.EqualTo(1));
                Assert.That(this.transactions.IsCommitting, Is.False);
                Assert.That(this.posts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifySubmitAsyncPreservesTimeoutAfterRetirement()
        {
            await this.LoadAsync(this.branch);
            var pending = this.transactions.SubmitAsync(this.changes, "Timeout");
            var postToken = await this.posted.Task.WaitAsync(Deadline);
            this.session.Close();
            var timeout = new TaskCanceledException("Transport timeout", new TimeoutException(), postToken);
            this.response.SetException(timeout);
            var result = await pending.WaitAsync(Deadline);

            Assert.That(result.IsError, Is.True);
            var hasTimeout = result.FirstError.TryGetException<TaskCanceledException>(out var cause);
            Assert.That(hasTimeout, Is.True);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.FirstError.Code, Is.EqualTo(SessionErrors.UnavailableCode));
                Assert.That(cause.InnerException, Is.TypeOf<TimeoutException>());
                Assert.That(this.posts, Is.EqualTo(1));
                Assert.That(this.changes.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyQueuedEditCannotFollowAnOrderedBranchSwitch()
        {
            await this.LoadAsync(this.branch);
            var first = this.transactions.SubmitAsync(this.changes, "First");
            await this.posted.Task.WaitAsync(Deadline);
            var replacement = this.LoadAsync(Guid.NewGuid());
            var queued = this.transactions.SubmitAsync(this.changes, "Queued");
            this.response.SetResult(this.Confirmed());
            var result = await first.WaitAsync(Deadline);
            await replacement.WaitAsync(Deadline);
            var stale = await queued.WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value.Id, Is.EqualTo(this.commit));
                Assert.That(stale.FirstError.Code, Is.EqualTo(ErrorCodes.Conflict));
                Assert.That(this.posts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyQueuedEditUsesTheSameLogicalBranchAfterNavigationBack()
        {
            await this.LoadAsync(this.branch);
            var first = this.transactions.SubmitAsync(this.changes, "First");
            await this.posted.Task.WaitAsync(Deadline);
            var away = this.LoadAsync(Guid.NewGuid());
            var back = this.LoadAsync(this.branch);
            var nextChanges = new ChangeSet();
            var nextId = Guid.NewGuid();
            nextChanges.Delete(nextId);
            var queued = this.transactions.SubmitAsync(nextChanges, "Second");
            var firstResponse = this.response;
            this.response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var nextCommit = Guid.NewGuid();
            this.response.SetResult(Json(HttpStatusCode.Created, $$"""{"@type":"Commit","@id":"{{nextCommit}}"}"""));
            firstResponse.SetResult(this.Confirmed());

            var original = await first.WaitAsync(Deadline);
            await Task.WhenAll(away, back).WaitAsync(Deadline);
            var result = await queued.WaitAsync(Deadline);

            using var json = JsonDocument.Parse(this.body);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(original.Value.Id, Is.EqualTo(this.commit));
                Assert.That(result.Value.Id, Is.EqualTo(nextCommit));
                Assert.That(this.posts, Is.EqualTo(2));
                Assert.That(this.destination.AbsolutePath, Is.EqualTo($"/api/projects/{this.project}/commits"));
                Assert.That(this.destination.Query, Is.EqualTo($"?branchId={this.branch}"));
                Assert.That(json.RootElement.GetProperty("change")[0].GetProperty("identity").GetProperty("@id").GetGuid(), Is.EqualTo(nextId));
                Assert.That(nextChanges.Count, Is.EqualTo(1));
                Assert.That(this.transactions.IsCommitting, Is.False);
            }
        }

        [Test]
        public async Task VerifyQueuedEditCannotFollowReconnectionToIdenticalBranch()
        {
            await this.LoadAsync(this.branch);
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var delayedSession = new Mock<ISessionService>(MockBehavior.Strict);
            delayedSession.Setup(x => x.ExecuteAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task>>(), CancellationToken.None))
                .Returns((Func<ISessionContext, CancellationToken, Task> operation, CancellationToken token) => this.session.ExecuteAsync(operation, token));
            delayedSession.Setup(x => x.MutateAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>>>(), CancellationToken.None))
                .Returns(async (Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>> operation, CancellationToken token) =>
                {
                    var result = await this.session.MutateAsync(operation, token);
                    finished.TrySetResult();
                    await resume.Task.WaitAsync(Deadline, token);
                    return result;
                });
            await using var service = new TransactionService(delayedSession.Object, this.scope.ServiceProvider.GetRequiredService<ICommitService>());
            var first = service.SubmitAsync(this.changes, "First");
            await this.posted.Task.WaitAsync(Deadline);
            var queued = service.SubmitAsync(this.changes, "Queued");
            this.response.SetResult(this.Confirmed());
            await finished.Task.WaitAsync(Deadline);

            try
            {
                await this.OpenAsync();
                await this.LoadAsync(this.branch);
            }
            finally
            {
                resume.SetResult();
            }

            var confirmed = await first.WaitAsync(Deadline);
            var stale = await queued.WaitAsync(Deadline);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmed.Value.Id, Is.EqualTo(this.commit));
                Assert.That(stale.FirstError.Code, Is.EqualTo(ErrorCodes.Conflict));
                Assert.That(this.posts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyRetirementCancelsWaitForAdmissionWithoutPosting()
        {
            await this.LoadAsync(this.branch);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var blocker = this.session.MutateAsync<Success>(async (_, _) =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(Deadline, CancellationToken.None);
                return Result.Success;
            });
            await entered.Task.WaitAsync(Deadline);
            var queued = this.transactions.SubmitAsync(this.changes, "Waiting");

            try
            {
                this.session.Close();
                var retired = await queued.WaitAsync(Deadline);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(retired.FirstError.Code, Is.EqualTo(SessionErrors.ClosedCode));
                    Assert.That(this.posts, Is.Zero);
                    Assert.That(this.transactions.IsCommitting, Is.False);
                }
            }
            finally
            {
                release.SetResult();
                await blocker.WaitAsync(Deadline);
            }
        }

        [Test]
        public async Task VerifyAdmittedCommitCompletesOnItsOriginalConnectionWhenRetiredDuringSerialization()
        {
            var serializing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var serializer = new Mock<ISerializer>(MockBehavior.Strict);
            serializer.Setup(x => x.SerializeRequestAsync(It.IsAny<IRequest>(), It.IsAny<SerializationModeKind>(), It.IsAny<bool>(), It.IsAny<Stream>(),
                    It.IsAny<JsonWriterOptions>(), It.IsAny<CancellationToken>()))
                .Returns(async (IRequest request, SerializationModeKind mode, bool derived, Stream stream, JsonWriterOptions options, CancellationToken token) =>
                {
                    serializing.SetResult();
                    await resume.Task.WaitAsync(Deadline, token);
                    await new Serializer().SerializeRequestAsync(request, mode, derived, stream, options, token);
                });
            var native = new Session(this.scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(), new DeSerializer(), serializer.Object, new Assembler());
            await using var sdk = new SessionService(native, Mock.Of<Microsoft.Extensions.Logging.ILogger<SessionService>>());
            await using var service = new TransactionService(sdk, new CommitService(sdk));
            var opened = await sdk.OpenAsync(Server).WaitAsync(Deadline);
            Assert.That(opened.IsError, Is.False);
            var loaded = await sdk.ExecuteAsync((context, token) => context.LoadBranchHead(this.project, this.branch, token)).WaitAsync(Deadline);
            Assert.That(loaded.IsError, Is.False);
            this.response.SetResult(this.Confirmed());
            var submission = service.SubmitAsync(this.changes, "Admitted");
            await serializing.Task.WaitAsync(Deadline);

            sdk.Close();
            var replacement = new Uri("https://replacement.example/api");
            var reopening = sdk.OpenAsync(replacement);
            try
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(sdk.ServerAddress, Is.Null);
                    Assert.That(this.posts, Is.Zero);
                    Assert.That(service.IsCommitting, Is.True);
                }
            }
            finally
            {
                resume.SetResult();
            }

            var result = await submission.WaitAsync(Deadline);
            var reopened = await reopening.WaitAsync(Deadline);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value.Id, Is.EqualTo(this.commit));
                Assert.That(this.destination, Is.EqualTo(new Uri($"{Server}/projects/{this.project}/commits?branchId={this.branch}")));
                Assert.That(this.posts, Is.EqualTo(1));
                Assert.That(this.changes.Count, Is.EqualTo(1));
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(reopened.IsError, Is.False);
                Assert.That(sdk.ServerAddress, Is.EqualTo(replacement));
            }
        }

        [Test]
        public async Task VerifyCloseAfterBranchValidationPreventsPost()
        {
            await this.LoadAsync(this.branch);
            var sdk = this.scope.ServiceProvider.GetRequiredService<ICommitService>();
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            commits.Setup(x => x.CommitAsync(this.project, this.branch, this.changes, "Closing", CancellationToken.None)).Returns(() =>
            {
                this.session.Close();
                return sdk.CommitAsync(this.project, this.branch, this.changes, "Closing");
            });
            await using var service = new TransactionService(this.session, commits.Object);
            var result = await service.SubmitAsync(this.changes, "Closing").WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(this.posts, Is.Zero);
            }
            commits.VerifyAll();
        }

        [Test]
        public async Task VerifyNoPostWithoutLoadedBranchOrOpenSession()
        {
            var unloaded = await this.transactions.SubmitAsync(this.changes, "Unloaded");
            this.session.Close();
            var closed = await this.transactions.SubmitAsync(this.changes, "Closed");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(unloaded.FirstError.Code, Is.EqualTo(ErrorCodes.Validation));
                Assert.That(closed.FirstError.Code, Is.EqualTo(SessionErrors.NotOpenCode));
                Assert.That(this.posts, Is.Zero);
            }
        }

        [Test]
        public async Task VerifyCircuitClosureClearsOnlyTheSharedServerAssembler()
        {
            var local = this.scope.ServiceProvider.GetRequiredService<IAssembler>();
            var native = this.scope.ServiceProvider.GetRequiredService<ISession>();
            var id = Guid.NewGuid();
            local.Synchronize([new DtoNamespace { Id = id, ElementId = "library", DeclaredName = "Local" }]);
            native.Assembler.Synchronize([new DtoNamespace { Id = id, ElementId = "server", DeclaredName = "Remote" }]);
            var canonical = local.Cache[id].Value;
            var handler = this.scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();

            await handler.OnCircuitClosedAsync(null, CancellationToken.None);
            await this.scope.DisposeAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(native.Assembler.Cache, Is.Empty);
                Assert.That(local.Cache[id].Value, Is.SameAs(canonical));
                Assert.That(local.Cache[id].Value.DeclaredName, Is.EqualTo("Local"));
            }
        }

        private async Task OpenAsync()
        {
            var opened = await this.session.OpenAsync(Server).WaitAsync(Deadline);
            Assert.That(opened.IsError, Is.False);
        }

        private async Task LoadAsync(Guid branchId)
        {
            var loaded = await this.session.ExecuteAsync((context, token) => context.LoadBranchHead(this.project, branchId, token)).WaitAsync(Deadline);
            Assert.That(loaded.IsError, Is.False);
        }

        private HttpResponseMessage Confirmed() => Json(HttpStatusCode.Created, $$"""{"@type":"Commit","@id":"{{this.commit}}"}""");

        private static HttpResponseMessage Json(HttpStatusCode status, string payload) =>
            new(status) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };

        private async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get)
            {
                return request.RequestUri.AbsolutePath.EndsWith("/projects", StringComparison.Ordinal)
                    ? Json(HttpStatusCode.OK, "[]")
                    : Json(HttpStatusCode.OK, $$"""{"@type":"Branch","@id":"{{request.RequestUri.Segments[^1]}}","head":null}""");
            }

            Interlocked.Increment(ref this.posts);
            this.destination = request.RequestUri;
            this.body = await request.Content.ReadAsStringAsync(cancellationToken);
            var reply = this.response.Task;
            this.posted.TrySetResult(cancellationToken);
            return await reply.WaitAsync(cancellationToken);
        }
    }
}
