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
    using System.Reactive.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Transactions;
    using Mycelium.Bloom.Tests.Common;
    using Mycelium.SDK.REST;

    using ReactiveUI;

    using Commit = SysML2.NET.PSM.DTO.Commit;

    [TestFixture]
    public sealed class TransactionServiceTestFixture
    {
        private static readonly bool[] ExpectedBusyStates = [false, true, false];

        private static readonly string[] ExpectedSubmissionOrder = ["First", "Second", "Third"];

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
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit model", CancellationToken.None)).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object);
            var busy = new List<bool>();
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(busy.Add);

            var pending = service.SubmitAsync(changes, "Edit model");

            Assert.That(service.IsCommitting, Is.True);
            completion.SetResult(expected);
            var result = await pending;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value, Is.SameAs(expected));
                Assert.That(changes.Count, Is.EqualTo(edits));
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(busy, Is.EqualTo(ExpectedBusyStates));
            }
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit model", CancellationToken.None), Times.Once);
            commits.VerifyNoOtherCalls();
        }

        [Test]
        public async Task VerifySubmitAsyncWithoutWorkspaceSendsNothing()
        {
            var session = TransactionSession.Create(() => null);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object);

            var result = await service.SubmitAsync(new ChangeSet(), "Edit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(result.FirstError.Code, Is.EqualTo(ErrorCodes.Validation));
                Assert.That(service.IsCommitting, Is.False);
            }
            commits.VerifyNoOtherCalls();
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
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None)).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object);

            var pending = service.SubmitAsync(changes, "Edit");

            Assert.That(service.IsCommitting, Is.True);
            completion.SetResult(rejection);
            var result = await pending;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Errors, Is.EqualTo([rejection]));
                Assert.That(result.FirstError.Metadata, Is.SameAs(rejection.Metadata));
                Assert.That(changes.Count, Is.EqualTo(1));
                Assert.That(service.IsCommitting, Is.False);
            }
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None), Times.Once);
            var retry = await service.SubmitAsync(changes, "Edit");
            Assert.That(retry.Errors, Is.EqualTo(result.Errors));
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Edit", CancellationToken.None), Times.Exactly(2));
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
            using var service = new TransactionService(session.Object, commits.Object);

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
            commits.Setup(x => x.CommitAsync(firstTarget.ProjectId, firstTarget.BranchId, firstChanges, "First", CancellationToken.None)).Returns(firstCompletion.Task);
            commits.Setup(x => x.CommitAsync(secondTarget.ProjectId, secondTarget.BranchId, secondChanges, "Second", CancellationToken.None)).Returns(() =>
            {
                secondStarted.SetResult();
                return secondCompletion.Task;
            });
            using var service = new TransactionService(session.Object, commits.Object);

            var first = service.SubmitAsync(firstChanges, "First");
            current = secondTarget;
            Task<ErrorOr<Commit>> second = null;
            await Task.Run(() => { second = service.SubmitAsync(secondChanges, "Second"); });

            commits.Verify(x => x.CommitAsync(secondTarget.ProjectId, secondTarget.BranchId, secondChanges, "Second", CancellationToken.None), Times.Never);
            firstCompletion.SetResult(new Commit());
            await first;
            await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.That(service.IsCommitting, Is.True);
            secondCompletion.SetResult(Error.Unexpected("Server.Unavailable", "Unavailable"));
            await second;

            Assert.That(service.IsCommitting, Is.False);
            commits.VerifyAll();
            commits.VerifyNoOtherCalls();
        }

        [Test]
        public async Task VerifySubmitAsyncRejectsTargetReplacedByBusyObserver()
        {
            var current = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => current);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object);
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Where(busy => busy)
                .Subscribe(_ => current = (current.ProjectId, Guid.NewGuid()));

            var result = await service.SubmitAsync(new ChangeSet(), "Stale edit");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(result.FirstError.Code, Is.EqualTo(ErrorCodes.Conflict));
                Assert.That(service.IsCommitting, Is.False);
            }
            commits.VerifyNoOtherCalls();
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
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None)).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object);

            var first = service.SubmitAsync(changes, "First");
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
            }
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
            commits.VerifyNoOtherCalls();
        }

        [Test]
        public void VerifyConstructorRejectsMissingDependencies()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => new TransactionService(null, Mock.Of<ICommitService>()), Throws.ArgumentNullException);
                Assert.That(() => new TransactionService(Mock.Of<ISessionService>(), null), Throws.ArgumentNullException);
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
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None)).Returns(completion.Task);
            var service = new TransactionService(session.Object, commits.Object);
            var notifications = 0;
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(_ => notifications++);
            Task<ErrorOr<Commit>> first;
            Task<ErrorOr<Commit>> queued;
            using (service)
            {
                first = service.SubmitAsync(changes, "First");
                queued = service.SubmitAsync(new ChangeSet(), "Queued");
            }

            Assert.That(service.Dispose, Throws.Nothing);
            var atDisposal = notifications;
            completion.SetResult(new Commit());
            await first;

            await Assert.ThatAsync(async () => await queued, Throws.TypeOf<ObjectDisposedException>());
            await Assert.ThatAsync(async () => await service.SubmitAsync(new ChangeSet(), "New"), Throws.TypeOf<ObjectDisposedException>());
            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.IsCommitting, Is.False);
                Assert.That(notifications, Is.EqualTo(atDisposal));
            }
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
            commits.VerifyNoOtherCalls();
        }

        [Test]
        public void VerifyDisposeDuringBusyNotificationSendsNothing()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            using var service = new TransactionService(session.Object, commits.Object);
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Where(busy => busy).Subscribe(_ => service.Dispose());

            Assert.That(async () => await service.SubmitAsync(new ChangeSet(), "Disposed"), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(service.IsCommitting, Is.False);
            commits.VerifyNoOtherCalls();
        }

        [Test]
        public async Task VerifySubmitAsyncProcessesPendingActionsInOrder()
        {
            var target = (ProjectId: Guid.NewGuid(), BranchId: Guid.NewGuid());
            var session = TransactionSession.Create(() => target);
            var commits = new Mock<ICommitService>(MockBehavior.Strict);
            var firstCompletion = new TaskCompletionSource<ErrorOr<Commit>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var order = new List<string>();
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, It.IsAny<ChangeSet>(), It.IsAny<string>(), CancellationToken.None))
                .Returns((Guid _, Guid _, ChangeSet _, string description, CancellationToken _) =>
                {
                    order.Add(description);
                    return description == "First" ? firstCompletion.Task : Task.FromResult<ErrorOr<Commit>>(new Commit());
                });
            using var service = new TransactionService(session.Object, commits.Object);
            var busy = new List<bool>();
            using var subscription = service.WhenAnyValue(x => x.IsCommitting).Subscribe(busy.Add);

            var first = service.SubmitAsync(new ChangeSet(), "First");
            var second = service.SubmitAsync(new ChangeSet(), "Second");
            var third = service.SubmitAsync(new ChangeSet(), "Third");

            try
            {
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
            using var service = new TransactionService(session.Object, commits.Object);

            await Assert.ThatAsync(async () => await service.SubmitAsync(changes, "First"), Throws.TypeOf(failure.GetType()));
            var result = await service.SubmitAsync(changes, "Second");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Value, Is.SameAs(expected));
                Assert.That(service.IsCommitting, Is.False);
            }
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "Second", CancellationToken.None), Times.Once);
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
            commits.Setup(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None)).Returns(completion.Task);
            using var service = new TransactionService(session.Object, commits.Object);
            var first = service.SubmitAsync(changes, "First");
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
            await stopped;
            await Assert.ThatAsync(async () => await service.DisposeAsync(), Throws.Nothing);

            Assert.That(result.Value, Is.SameAs(expected));
            commits.Verify(x => x.CommitAsync(target.ProjectId, target.BranchId, changes, "First", CancellationToken.None), Times.Once);
            commits.VerifyNoOtherCalls();
        }
    }
}
