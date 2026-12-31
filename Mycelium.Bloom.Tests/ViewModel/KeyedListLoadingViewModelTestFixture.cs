// ------------------------------------------------------------------------------------------------
// <copyright file="KeyedListLoadingViewModelTestFixture.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reactive.Linq;
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.ViewModel;

    using ReactiveUI;

    [TestFixture]
    public sealed class KeyedListLoadingViewModelTestFixture
    {
        private static readonly string[] EditedNames = ["created", "first", "renamed"];

        private static readonly string[] LoadedThenInserted = ["after", "first"];

        private static readonly string[] FreshNames = ["fresh"];

        private static readonly string[] CreatedNames = ["created", "first"];

        private Mock<ILogger> logger;

        private SynchronizationContext testContext;

        [SetUp]
        public void SetUp()
        {
            this.testContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            this.logger = new Mock<ILogger>();
        }

        [TearDown]
        public void TearDown()
        {
            SynchronizationContext.SetSynchronizationContext(this.testContext);
        }

        private static ErrorOr<IReadOnlyList<Widget>> Loaded(params Widget[] widgets) => widgets;

        [Test]
        public void VerifyRowsAreReplacedRemovedAndInsertedByKey()
        {
            using var viewModel = new TestKeyedListLoadingViewModel(this.logger.Object, _ => Task.FromResult(Loaded(new Widget(1, "first"), new Widget(2, "second"), new Widget(3, "third"))));

            viewModel.Replace(new Widget(3, "renamed"));
            viewModel.Replace(new Widget(9, "unknown"));
            viewModel.Remove(2);
            viewModel.Remove(9);
            viewModel.Insert(new Widget(4, "created"));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(viewModel.Rows.Select(row => row.Name), Is.EqualTo(EditedNames));
                Assert.That(viewModel.Find(3)?.Name, Is.EqualTo("renamed"));
                Assert.That(viewModel.Find(2), Is.Null);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyARowIsInsertedOnlyIntoALoadedList(bool fails)
        {
            var pending = new TaskCompletionSource<ErrorOr<IReadOnlyList<Widget>>>();
            using var viewModel = new TestKeyedListLoadingViewModel(this.logger.Object, _ => pending.Task);

            viewModel.Insert(new Widget(4, "while loading"));
            pending.SetResult(fails ? Error.NotFound(ErrorCodes.NotFound, "Gone.") : Loaded(new Widget(1, "first")));
            viewModel.Insert(new Widget(5, "after"));

            Assert.That(viewModel.Rows.Select(row => row.Name), fails ? Is.Empty : Is.EqualTo(LoadedThenInserted));
        }

        [Test]
        public void VerifyAReloadCancelsTheRunningLoadSoItsLateRowsNeverShow()
        {
            var loads = new List<(CancellationToken Token, TaskCompletionSource<ErrorOr<IReadOnlyList<Widget>>> Result)>();
            using var viewModel = new TestKeyedListLoadingViewModel(this.logger.Object, token =>
            {
                var result = new TaskCompletionSource<ErrorOr<IReadOnlyList<Widget>>>();
                loads.Add((token, result));
                return result.Task;
            });

            viewModel.Reload();
            loads[1].Result.SetResult(Loaded(new Widget(2, "fresh")));
            loads[0].Result.SetResult(Loaded(new Widget(1, "stale")));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loads[0].Token.IsCancellationRequested, Is.True);
                Assert.That(viewModel.IsBusy, Is.False);
                Assert.That(viewModel.Rows.Select(row => row.Name), Is.EqualTo(FreshNames));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void VerifyARowDialogClosesAndReloadsOnlyWhenItsRowIsGone(bool isGone)
        {
            var loads = 0;
            var closes = 0;
            var dialog = new Mock<IFormDialogViewModel<Widget, int>>();
            dialog.SetupGet(model => model.Results).Returns(Observable.Never<int>());
            dialog.SetupGet(model => model.DialogError).Returns(isGone ? Error.NotFound(ErrorCodes.NotFound, "Gone.") : Error.Conflict(ErrorCodes.Conflict, "Refused."));
            dialog.SetupGet(model => model.CloseCommand).Returns(ReactiveCommand.Create(() => { closes++; }));
            using var viewModel = new TestKeyedListLoadingViewModel(this.logger.Object, _ =>
            {
                loads++;
                return Task.FromResult(Loaded(new Widget(1, "first")));
            });

            viewModel.AttachRow(() => dialog.Object);

            Assert.That((closes, loads), Is.EqualTo(isGone ? (1, 2) : (0, 1)));
        }

        [Test]
        public async Task VerifyAnAttachedDialogFeedsTheListAndIsDisposedWithIt()
        {
            var viewModel = new TestKeyedListLoadingViewModel(this.logger.Object, _ => Task.FromResult(Loaded(new Widget(1, "first"))));
            var dialog = viewModel.Attach(() => new TestFormDialogViewModel(this.logger.Object, (name, _) => Task.FromResult<ErrorOr<string>>(name)));

            await dialog.OpenCommand.Execute("created").ToTask();
            await dialog.SubmitCommand.Execute().ToTask();
            var names = viewModel.Rows.Select(row => row.Name).ToList();
            viewModel.Dispose();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(names, Is.EqualTo(CreatedNames));
                Assert.That(() => dialog.Results.Subscribe(_ => { }), Throws.TypeOf<ObjectDisposedException>());
            }
        }
    }
}
