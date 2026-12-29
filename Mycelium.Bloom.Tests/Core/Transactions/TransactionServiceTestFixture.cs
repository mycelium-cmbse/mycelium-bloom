// ------------------------------------------------------------------------------------------------
// <copyright file="TransactionServiceTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.AspNetCore.Components.Server.Circuits;
    using Microsoft.Extensions.DependencyInjection;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Session;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.SDK.REST;

    using ReactiveUI;

    using SysML2.NET.Dal;
    using SysML2.NET.Serializer.Json;

    using SySML2.NET.REST;

    using Commit = SysML2.NET.PSM.DTO.Commit;
    using IRequest = SysML2.NET.PSM.DTO.IRequest;

    [TestFixture]
    public sealed class TransactionServiceTestFixture
    {
        private static readonly bool[] ExpectedBusyStates = [false, true, false];

        private static readonly string[] ExpectedSubmissionOrder = ["First", "Second", "Third"];

        private static readonly Uri Server = new("https://model.example/api");
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private ServiceProvider provider;
        private AsyncServiceScope scope;
        private ISessionService sdkSession;
        private ITransactionService transactions;
        private Guid project;
        private Guid branch;
        private Guid commit;
        private Guid deleted;
        private ChangeSet httpChanges;
        private TaskCompletionSource<HttpResponseMessage> response;
        private TaskCompletionSource<CancellationToken> posted;
        private string body;
        private Uri destination;
        private int posts;

        [TearDown]
        public async Task TearDown()
        {
            if (this.provider is null)
            {
                return;
            }

            this.response.TrySetCanceled();
            await this.scope.DisposeAsync();
            await this.provider.DisposeAsync();
            this.provider = null;
        }

        [Test]
        public async Task VerifySubmitAsyncAfterDisposeDoesNotAccessTheSession()
        {
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            await service.DisposeAsync();

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await service.SubmitAsync(new ChangeSet(), "Disposed"), Throws.TypeOf<ObjectDisposedException>());
                session.VerifyNoOtherCalls();
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifyDisposeDuringBusyChangeCannotPublishStaleState()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            var events = new List<(string Event, bool Busy)>();
            Task<ErrorOr<Commit>> queued = null;
            service.PropertyChanging += (_, args) =>
            {
                if (args.PropertyName == nameof(service.IsCommitting))
                {
                    events.Add(("Changing", service.IsCommitting));
                    if (queued is null)
                    {
                        queued = service.SubmitAsync(new ChangeSet(), "Queued");
                        service.Dispose();
                    }
                }
            };
            service.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(service.IsCommitting))
                {
                    events.Add(("Changed", service.IsCommitting));
                }
            };

            var first = service.SubmitAsync(new ChangeSet(), "First");

            await Assert.ThatAsync(async () => await first.WaitAsync(Deadline), Throws.TypeOf<ObjectDisposedException>());
            await service.StopAsync().WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await queued.WaitAsync(Deadline), Throws.TypeOf<ObjectDisposedException>());
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(events, Is.EqualTo([("Changing", false), ("Changed", true), ("Changing", true), ("Changed", false)]));
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifySubmitAsyncDoesNotRunTheReaderInline()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var changes = new ChangeSet();
            using var submitting = new ThreadLocal<bool>();
            var inline = false;
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None))
                .Callback(() => inline = submitting.Value).ReturnsAsync(new Commit());
            await using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            submitting.Value = true;
            var submission = service.SubmitAsync(changes, "Edit");
            submitting.Value = false;
            var result = await submission.WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.False);
                Assert.That(inline, Is.False);
                commits.VerifyAll();
            }
        }

        [TestCase(1)]
        [TestCase(3)]
        public async Task VerifySubmitAsyncForwardsOneActionAsOneCommit(int edits)
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var changes = new ChangeSet();
            for (var index = 0; index < edits; index++)
            {
                changes.Delete(Guid.NewGuid());
            }
            var expected = new Commit { Id = Guid.NewGuid() };
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit model", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            var busy = new List<bool>();
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(busy.Add);

            var pending = service.SubmitAsync(changes, "Edit model");
            await started.Task.WaitAsync(Deadline);

            Assert.That(service.IsCommitting, Is.True);
            completion.SetResult(expected);
            var result = await pending;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value, Is.SameAs(expected));
                Assert.That(changes.Count, Is.EqualTo(edits));
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(busy, Is.EqualTo(ExpectedBusyStates));
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit model", CancellationToken.None), Times.Once);
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifySubmitAsyncWithoutWorkspaceSendsNothing()
        {
            var session = TransactionSession.Create(() => null);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            var result = await service.SubmitAsync(new ChangeSet(), "Edit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(result.FirstError.Code, Is.EqualTo(ErrorCodes.Validation));
                Assert.That(service.IsCommitting, Is.False);
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifySubmitAsyncReturnsUnchangedErrorsAndAllowsExplicitRetry()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var changes = new ChangeSet();
            changes.Delete(Guid.NewGuid());
            var rejection = Error.Conflict("Server.Rejected", "The branch changed.", new Dictionary<string, object> { ["reason"] = "head" });
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            var pending = service.SubmitAsync(changes, "Edit");
            await started.Task.WaitAsync(Deadline);

            Assert.That(service.IsCommitting, Is.True);
            completion.SetResult(rejection);
            var result = await pending;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Errors, Is.EqualTo([rejection]));
                Assert.That(result.FirstError.Metadata, Is.SameAs(rejection.Metadata));
                Assert.That(changes.Count, Is.EqualTo(1));
                Assert.That(service.IsCommitting, Is.False);
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None), Times.Once);
            }

            var retry = await service.SubmitAsync(changes, "Edit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(retry.Errors, Is.EqualTo(result.Errors));
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None), Times.Exactly(2));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VerifySubmitAsyncClearsBusyAfterUnexpectedExceptionOrCancellation(bool cancelled)
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var changes = new ChangeSet();
            Exception failure = cancelled ? new OperationCanceledException() : new InvalidOperationException();
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None)).Throws(failure);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            Assert.That(async () => await service.SubmitAsync(changes, "Edit"), Throws.TypeOf(failure.GetType()));
            Assert.That(service.IsCommitting, Is.False);
        }

        [Test]
        public async Task VerifySubmitAsyncSerializesCallsAndKeepsBusyUntilAllCallsComplete()
        {
            var firstTarget = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var secondTarget = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var current = firstTarget;
            var session = TransactionSession.Create(() => current);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var firstCompletion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondCompletion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstChanges = new ChangeSet();
            var secondChanges = new ChangeSet();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(firstTarget.ProjectId, firstTarget.BranchId, firstChanges, "First", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(firstCompletion.Task);
            commits.Setup(x => x.CommitAsync(secondTarget.ProjectId, secondTarget.BranchId, secondChanges, "Second", CancellationToken.None)).Returns(() =>
            {
                secondStarted.SetResult();
                return secondCompletion.Task;
            });
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            var first = service.SubmitAsync(firstChanges, "First");
            await started.Task.WaitAsync(Deadline);
            current = secondTarget;
            Task<ErrorOr<Commit>> second = null;
            await Task.Run(() => { second = service.SubmitAsync(secondChanges, "Second"); });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(second.IsCompleted, Is.False);
                commits.Verify(x => x.CommitAsync(secondTarget.ProjectId, secondTarget.BranchId, secondChanges, "Second", CancellationToken.None), Times.Never);
            }
            firstCompletion.SetResult(new Commit());
            await first;
            await secondStarted.Task.WaitAsync(Deadline);

            Assert.That(service.IsCommitting, Is.True);
            secondCompletion.SetResult(Error.Unexpected("Server.Unavailable", "Unavailable"));
            await second;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.IsCommitting, Is.False);
                commits.VerifyAll();
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifySubmitAsyncRejectsTargetReplacedByBusyObserver()
        {
            var current = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => current);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Where(busy => busy)
                .Subscribe(_ => current = (current.ProjectId, Guid.NewGuid()));

            var result = await service.SubmitAsync(new ChangeSet(), "Stale edit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(result.FirstError.Code, Is.EqualTo(ErrorCodes.Conflict));
                Assert.That(service.IsCommitting, Is.False);
                commits.VerifyNoOtherCalls();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncRejectsQueuedEditAfterWorkspaceReplacementOrClearing(bool cleared)
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            (Guid ProjectId, Guid BranchId)? current = target;
            var session = TransactionSession.Create(() => current);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var changes = new ChangeSet();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            var first = service.SubmitAsync(changes, "First");
            await started.Task.WaitAsync(Deadline);
            var second = service.SubmitAsync(new ChangeSet(), "Stale edit");
            current = cleared ? null : (target.ProjectId, Guid.NewGuid());
            completion.SetResult(new Commit());
            await first;
            var result = await second;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(result.FirstError.Code, Is.EqualTo(ErrorCodes.Conflict));
                Assert.That(service.IsCommitting, Is.False);
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public void VerifyConstructorRejectsMissingDependencies()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new TransactionService(Mock.Of<ISessionService>(), Mock.Of<ICommitService>(), null), Throws.ArgumentNullException);
                Assert.That(() => new TransactionService(null, Mock.Of<ICommitService>(), TransactionSession.ReadyWorkspace()), Throws.ArgumentNullException);
                Assert.That(() => new TransactionService(Mock.Of<ISessionService>(), null, TransactionSession.ReadyWorkspace()), Throws.ArgumentNullException);
            }
        }

        [Test]
        public async Task VerifyDisposeRejectsQueuedAndNewSubmissionsWithoutLatePublication()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var changes = new ChangeSet();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            var notifications = new List<bool>();
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(notifications.Add);
            Task<ErrorOr<Commit>> first;
            Task<ErrorOr<Commit>> queued;
            using (service)
            {
                first = service.SubmitAsync(changes, "First");
                await started.Task.WaitAsync(Deadline);
                queued = service.SubmitAsync(new ChangeSet(), "Queued");
            }

            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.Dispose, Throws.Nothing);
                Assert.That(service.IsCommitting, Is.True);
                await Assert.ThatAsync(async () => await service.SubmitAsync(new ChangeSet(), "During shutdown"), Throws.TypeOf<ObjectDisposedException>());
            }

            var confirmed = new Commit();
            completion.SetResult(confirmed);
            var result = await first.WaitAsync(Deadline);
            await service.StopAsync().WaitAsync(Deadline);
            var atShutdown = notifications.Count;

            await Assert.ThatAsync(async () => await queued, Throws.TypeOf<ObjectDisposedException>());
            await Assert.ThatAsync(async () => await service.SubmitAsync(new ChangeSet(), "New"), Throws.TypeOf<ObjectDisposedException>());
            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(notifications, Is.EqualTo(ExpectedBusyStates));
                Assert.That(notifications, Has.Count.EqualTo(atShutdown));
                Assert.That(result.Value, Is.SameAs(confirmed));
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public void VerifyDisposeDuringBusyNotificationSendsNothing()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Where(busy => busy).Subscribe(_ => service.Dispose());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(async () => await service.SubmitAsync(new ChangeSet(), "Disposed"), Throws.TypeOf<ObjectDisposedException>());
                Assert.That(service.IsCommitting, Is.False);
                commits.VerifyNoOtherCalls();
            }
        }

        [Test]
        public async Task VerifySubmitAsyncProcessesPendingActionsInOrder()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var firstCompletion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var order = new List<string>();
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, It.IsAny<ChangeSet>(), It.IsAny<string>(), CancellationToken.None))
                .Returns((Guid _, Guid _, ChangeSet _, string description, CancellationToken _) =>
                {
                    order.Add(description);
                    started.TrySetResult();
                    return description == "First" ? firstCompletion.Task : Task.FromResult<ErrorOr<Commit>>(new Commit());
                });
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            var busy = new List<bool>();
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(busy.Add);

            var first = service.SubmitAsync(new ChangeSet(), "First");
            var second = service.SubmitAsync(new ChangeSet(), "Second");
            var third = service.SubmitAsync(new ChangeSet(), "Third");

            try
            {
                await started.Task.WaitAsync(Deadline);
                Assert.That(order, Has.Count.EqualTo(1));
            }
            finally
            {
                firstCompletion.TrySetResult(new Commit());
            }
            await Task.WhenAll(first, second, third);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(order, Is.EqualTo(ExpectedSubmissionOrder));
                Assert.That(busy, Is.EqualTo(ExpectedBusyStates));
                Assert.That(service.IsCommitting, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncContinuesAfterSdkFailure(bool cancelled)
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var changes = new ChangeSet();
            Exception failure = cancelled ? new OperationCanceledException() : new InvalidOperationException();
            var expected = new Commit { Id = Guid.NewGuid() };
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None)).Throws(failure);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Second", CancellationToken.None)).ReturnsAsync(expected);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());

            await Assert.ThatAsync(async () => await service.SubmitAsync(changes, "First"), Throws.TypeOf(failure.GetType()));
            var result = await service.SubmitAsync(changes, "Second");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value, Is.SameAs(expected));
                Assert.That(service.IsCommitting, Is.False);
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Second", CancellationToken.None), Times.Once);
            }
        }

        [Test]
        public async Task VerifyDisposeAsyncWaitsForActiveSubmissionAndRejectsQueuedWork()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var changes = new ChangeSet();
            var expected = new Commit { Id = Guid.NewGuid() };
            var completion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None))
                .Callback(() => started.TrySetResult()).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object, TransactionSession.ReadyWorkspace());
            var first = service.SubmitAsync(changes, "First");
            await started.Task.WaitAsync(Deadline);
            var queued = service.SubmitAsync(new ChangeSet(), "Queued");

            var stopped = service.DisposeAsync().AsTask();

            try
            {
                Assert.That(stopped.IsCompleted, Is.False);
            }
            finally
            {
                completion.TrySetResult(expected);
            }
            var result = await first;
            await Assert.ThatAsync(async () => await queued, Throws.TypeOf<ObjectDisposedException>());
            await stopped.WaitAsync(Deadline);
            await Assert.ThatAsync(async () => await service.DisposeAsync(), Throws.Nothing);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value, Is.SameAs(expected));
                Assert.That(service.IsCommitting, Is.False);
                commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
                commits.VerifyNoOtherCalls();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncUsesLoadedBranchAndPreservesResponseDuringRetirement(bool rejected)
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            Assert.That(this.sdkSession.CurrentCommit, Is.Null);
            var pending = this.transactions.SubmitAsync(this.httpChanges, "Delete element");
            var postToken = await this.posted.Task.WaitAsync(Deadline);
            var queued = this.transactions.SubmitAsync(this.httpChanges, "Queued");
            this.sdkSession.Close();
            var reopening = this.sdkSession.OpenAsync(Server);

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
                Assert.That(this.httpChanges.Count, Is.EqualTo(1));
                Assert.That(this.transactions.IsCommitting, Is.False);
                Assert.That(this.posts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifySubmitAsyncPreservesTimeoutAfterRetirement()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var pending = this.transactions.SubmitAsync(this.httpChanges, "Timeout");
            var postToken = await this.posted.Task.WaitAsync(Deadline);
            this.sdkSession.Close();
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
                Assert.That(this.httpChanges.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyQueuedEditCannotFollowAnOrderedBranchSwitch()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var first = this.transactions.SubmitAsync(this.httpChanges, "First");
            await this.posted.Task.WaitAsync(Deadline);
            var replacement = this.LoadAsync(Guid.NewGuid());
            var queued = this.transactions.SubmitAsync(this.httpChanges, "Queued");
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
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var first = this.transactions.SubmitAsync(this.httpChanges, "First");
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
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var service = this.ObserveMutation(async (mutation, token) =>
            {
                var result = await mutation;
                finished.TrySetResult();
                await resume.Task.WaitAsync(Deadline, token);
                return result;
            });
            var first = service.SubmitAsync(this.httpChanges, "First");
            await this.posted.Task.WaitAsync(Deadline);
            var queued = service.SubmitAsync(this.httpChanges, "Queued");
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
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var blocker = this.sdkSession.MutateAsync<Success>(async (_, _) =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(Deadline, CancellationToken.None);
                return Result.Success;
            });
            await entered.Task.WaitAsync(Deadline);
            var submitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var service = this.ObserveMutation((mutation, _) =>
            {
                submitted.SetResult();
                return mutation;
            });
            var queued = service.SubmitAsync(this.httpChanges, "Waiting");

            try
            {
                await submitted.Task.WaitAsync(Deadline);
                this.sdkSession.Close();
                var retired = await queued.WaitAsync(Deadline);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(retired.FirstError.Code, Is.EqualTo(SessionErrors.ClosedCode));
                    Assert.That(this.posts, Is.Zero);
                    Assert.That(service.IsCommitting, Is.False);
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
            await this.OpenSessionAsync();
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
            await using var service = new TransactionService(sdk, new CommitService(sdk), TransactionSession.ReadyWorkspace());
            var opened = await sdk.OpenAsync(Server).WaitAsync(Deadline);
            Assert.That(opened.IsError, Is.False);
            var loaded = await sdk.ExecuteAsync((context, token) => context.LoadBranchHead(this.project, this.branch, token)).WaitAsync(Deadline);
            Assert.That(loaded.IsError, Is.False);
            this.response.SetResult(this.Confirmed());
            var submission = service.SubmitAsync(this.httpChanges, "Admitted");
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
                Assert.That(this.httpChanges.Count, Is.EqualTo(1));
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(reopened.IsError, Is.False);
                Assert.That(sdk.ServerAddress, Is.EqualTo(replacement));
            }
        }

        [Test]
        public async Task VerifyCloseAfterBranchValidationPreventsPost()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var sdk = this.scope.ServiceProvider.GetRequiredService<ICommitService>();
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            commits.Setup(x => x.CommitAsync(this.project, this.branch, this.httpChanges, "Closing", CancellationToken.None)).Returns(() =>
            {
                this.sdkSession.Close();
                return sdk.CommitAsync(this.project, this.branch, this.httpChanges, "Closing");
            });
            await using var service = new TransactionService(this.sdkSession, commits.Object, TransactionSession.ReadyWorkspace());
            var result = await service.SubmitAsync(this.httpChanges, "Closing").WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(this.posts, Is.Zero);
                commits.VerifyAll();
            }
        }

        [Test]
        public async Task VerifyNoPostWithoutLoadedBranchOrOpenSession()
        {
            await this.OpenSessionAsync();
            var unloaded = await this.transactions.SubmitAsync(this.httpChanges, "Unloaded");
            this.sdkSession.Close();
            var closed = await this.transactions.SubmitAsync(this.httpChanges, "Closed");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(unloaded.FirstError.Code, Is.EqualTo(ErrorCodes.Validation));
                Assert.That(closed.FirstError.Code, Is.EqualTo(SessionErrors.NotOpenCode));
                Assert.That(this.posts, Is.Zero);
            }
        }

        [Test]
        public async Task VerifyStopAsyncRejectsSubmissionWaitingForSessionMutation()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var blocker = this.sdkSession.MutateAsync<Success>(async (_, _) =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(Deadline, CancellationToken.None);
                return Result.Success;
            });
            await entered.Task.WaitAsync(Deadline);
            var submitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var service = this.ObserveMutation((mutation, _) =>
            {
                submitted.SetResult();
                return mutation;
            });
            var waiting = service.SubmitAsync(this.httpChanges, "Waiting");
            Task shutdown;

            try
            {
                await submitted.Task.WaitAsync(Deadline);
                Assert.That(service.IsCommitting, Is.True);
                shutdown = service.StopAsync();
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(waiting.IsCompleted, Is.False);
                    Assert.That(shutdown.IsCompleted, Is.False);
                    Assert.That(service.IsCommitting, Is.True);
                }
            }
            finally
            {
                release.SetResult();
                await blocker.WaitAsync(Deadline);
            }

            await shutdown.WaitAsync(Deadline);
            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await waiting, Throws.TypeOf<ObjectDisposedException>());
                Assert.That(this.sdkSession.ServerAddress, Is.EqualTo(Server));
                Assert.That(this.posts, Is.Zero);
                Assert.That(service.IsCommitting, Is.False);
            }
        }

        [Test]
        public async Task VerifyStopAsyncDrainsTheAcceptedPostEvenWhenAnObserverThrows()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var active = this.transactions.SubmitAsync(this.httpChanges, "Accepted");
            var token = await this.posted.Task.WaitAsync(Deadline);
            var queued = this.transactions.SubmitAsync(this.httpChanges, "Queued");
            var failure = new InvalidOperationException("Notification failed");
            this.transactions.PropertyChanging += (_, args) =>
            {
                if (args.PropertyName == nameof(this.transactions.IsCommitting) && this.transactions.IsCommitting)
                {
                    throw failure;
                }
            };

            var shutdown = this.transactions.StopAsync();

            try
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(shutdown.IsCompleted, Is.False);
                    Assert.That(token.IsCancellationRequested, Is.False);
                    Assert.That(this.transactions.IsCommitting, Is.True);
                }
            }
            finally
            {
                this.response.TrySetResult(this.Confirmed());
            }

            var confirmed = await active.WaitAsync(Deadline);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmed.Value.Id, Is.EqualTo(this.commit));
                await Assert.ThatAsync(async () => await queued.WaitAsync(Deadline), Throws.TypeOf<ObjectDisposedException>());
                await Assert.ThatAsync(async () => await shutdown.WaitAsync(Deadline), Throws.Exception.SameAs(failure));
                Assert.That(this.posts, Is.EqualTo(1));
                Assert.That(this.transactions.IsCommitting, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyDisposeAsyncReportsAnIdleObserverFailureWithoutReplacingTheCommitResult(bool rejected)
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var failure = this.ThrowOnIdleNotification();
            var active = this.transactions.SubmitAsync(this.httpChanges, "Accepted");
            await this.posted.Task.WaitAsync(Deadline);

            var shutdown = ((IAsyncDisposable)this.transactions).DisposeAsync().AsTask();
            this.response.SetResult(rejected
                ? Json(HttpStatusCode.Conflict, """{"@type":"Error","description":"The branch changed."}""")
                : this.Confirmed());
            var result = await active.WaitAsync(Deadline);

            Assert.That(result.IsError, Is.EqualTo(rejected));
            if (rejected)
            {
                Assert.That(result.FirstError.Description, Is.EqualTo("The branch changed."));
            }
            else
            {
                Assert.That(result.Value.Id, Is.EqualTo(this.commit));
            }

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await shutdown.WaitAsync(Deadline), Throws.Exception.SameAs(failure));
                Assert.That(this.transactions.IsCommitting, Is.False);
                Assert.That(this.posts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifyDisposeAsyncAfterDisposeDrainsWithoutConsumingTheIdleObserverFailure()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var failure = this.ThrowOnIdleNotification();
            Task<ErrorOr<Commit>> active;
            using ((IDisposable)this.transactions)
            {
                active = this.transactions.SubmitAsync(this.httpChanges, "Accepted");
                await this.posted.Task.WaitAsync(Deadline);
            }

            var drain = ((IAsyncDisposable)this.transactions).DisposeAsync().AsTask();
            try
            {
                Assert.That(drain.IsCompleted, Is.False);
            }
            finally
            {
                this.response.TrySetResult(this.Confirmed());
            }

            var confirmed = await active.WaitAsync(Deadline);
            await drain.WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(confirmed.Value.Id, Is.EqualTo(this.commit));
                Assert.That(this.posts, Is.EqualTo(1));
                Assert.That(this.transactions.IsCommitting, Is.False);
                await Assert.ThatAsync(async () => await this.transactions.StopAsync().WaitAsync(Deadline), Throws.Exception.SameAs(failure));
                await Assert.ThatAsync(async () => await ((IAsyncDisposable)this.transactions).DisposeAsync(), Throws.Nothing);
            }
        }

        [Test]
        public async Task VerifyStopAsyncDoesNotReclassifyAnAdmittedSdkFailure()
        {
            await this.OpenSessionAsync();
            await this.LoadAsync(this.branch);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            await using var service = new TransactionService(this.sdkSession, commits.Object, TransactionSession.ReadyWorkspace());
            var failure = new ObjectDisposedException("Transport");
            commits.Setup(x => x.CommitAsync(this.project, this.branch, this.httpChanges, "Admitted", CancellationToken.None))
                .Returns(() =>
                {
                    service.Dispose();
                    return Task.FromException<ErrorOr<Commit>>(failure);
                });

            var result = await service.SubmitAsync(this.httpChanges, "Admitted").WaitAsync(Deadline);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.FirstError.Code, Is.EqualTo(SessionErrors.FailedCode));
                Assert.That(result.FirstError.TryGetException<ObjectDisposedException>(out var cause), Is.True);
                Assert.That(cause, Is.SameAs(failure));
                Assert.That(service.IsCommitting, Is.False);
                commits.VerifyAll();
                commits.VerifyNoOtherCalls();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifySubmitAsyncAfterStopRejectsAnUnloadedOrClosedSession(bool closeCircuit)
        {
            await this.OpenSessionAsync();
            if (closeCircuit)
            {
                var handler = this.scope.ServiceProvider.GetServices<CircuitHandler>().OfType<SessionCircuitHandler>().Single();
                await handler.OnCircuitClosedAsync(null, CancellationToken.None).WaitAsync(Deadline);
            }
            else
            {
                await this.transactions.StopAsync().WaitAsync(Deadline);
            }

            using (Assert.EnterMultipleScope())
            {
                await Assert.ThatAsync(async () => await this.transactions.SubmitAsync(this.httpChanges, "Stopped"), Throws.TypeOf<ObjectDisposedException>());
                Assert.That(this.posts, Is.Zero);
            }
        }

        private InvalidOperationException ThrowOnIdleNotification()
        {
            var failure = new InvalidOperationException("Notification failed");
            this.transactions.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(this.transactions.IsCommitting) && !this.transactions.IsCommitting)
                {
                    throw failure;
                }
            };
            return failure;
        }

        private TransactionService ObserveMutation(Func<Task<ErrorOr<Commit>>, CancellationToken, Task<ErrorOr<Commit>>> observe)
        {
            var session = new Mock<ISessionService>(MockBehavior.Strict);
            session.Setup(x => x.ExecuteAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task>>(), CancellationToken.None))
                .Returns((Func<ISessionContext, CancellationToken, Task> operation, CancellationToken token) => this.sdkSession.ExecuteAsync(operation, token));
            session.Setup(x => x.MutateAsync(It.IsAny<Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>>>(), CancellationToken.None))
                .Returns((Func<ISessionContext, CancellationToken, Task<ErrorOr<Commit>>> operation, CancellationToken token) =>
                    observe(this.sdkSession.MutateAsync(operation, token), token));
            return new TransactionService(session.Object, this.scope.ServiceProvider.GetRequiredService<ICommitService>(), TransactionSession.ReadyWorkspace());
        }

        private async Task OpenSessionAsync()
        {
            this.project = Guid.NewGuid();
            this.branch = Guid.NewGuid();
            this.commit = Guid.NewGuid();
            this.deleted = Guid.NewGuid();
            this.httpChanges = new ChangeSet();
            this.httpChanges.Delete(this.deleted);
            this.posts = 0;
            this.response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            this.posted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            this.provider = TransactionSession.CreateProvider(this.RespondAsync, TransactionSession.ReadyWorkspace());
            this.scope = this.provider.CreateAsyncScope();
            this.sdkSession = this.scope.ServiceProvider.GetRequiredService<ISessionService>();
            this.transactions = this.scope.ServiceProvider.GetRequiredService<ITransactionService>();
            await this.OpenAsync();
        }

        private async Task OpenAsync()
        {
            var opened = await this.sdkSession.OpenAsync(Server).WaitAsync(Deadline);
            Assert.That(opened.IsError, Is.False);
        }

        private async Task LoadAsync(Guid branchId)
        {
            var loaded = await this.sdkSession.ExecuteAsync((context, token) => context.LoadBranchHead(this.project, branchId, token)).WaitAsync(Deadline);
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
