// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogViewModelBaseTestFixture.cs" company="Starion Group S.A.">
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
    using System.Reactive.Threading.Tasks;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Moq;

    using Mycelium.Bloom.Core;

    [TestFixture]
    public sealed class FormDialogViewModelBaseTestFixture
    {
        private static readonly string[] RenamedResult = ["Aurora"];

        private Mock<ILogger> logger;

        [SetUp]
        public void SetUp()
        {
            this.logger = new Mock<ILogger>();
        }

        [Test]
        public void VerifyAMissingInitializationIsNamed()
        {
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (name, _) => Task.FromResult<ErrorOr<string>>(name), initializeCommands: false);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => viewModel.IsBusy, Throws.InvalidOperationException.With.Message.Contains("InitializeCommands"));
                Assert.That(() => viewModel.CanSubmit, Throws.InvalidOperationException);
                Assert.That(() => viewModel.CanClose, Throws.InvalidOperationException);
            }
        }

        [Test]
        public async Task VerifyOpeningResetsTheFormAndASuccessPublishesTheResultAndCloses()
        {
            var published = new List<string>();
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (name, _) => Task.FromResult<ErrorOr<string>>(name));
            using var subscription = viewModel.Results.Subscribe(published.Add);

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            var opened = (viewModel.IsOpen, viewModel.Name, viewModel.CanSubmit, viewModel.CanClose);
            viewModel.Name = "Aurora";
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(opened, Is.EqualTo((true, "Orbiter", true, true)));
                Assert.That(viewModel.Subject, Is.EqualTo("Orbiter"));
                Assert.That(viewModel.IsOpen, Is.False);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(published, Is.EqualTo(RenamedResult));
            }
        }

        [TestCase("name", true)]
        [TestCase(null, false)]
        [TestCase("other", false)]
        public async Task VerifyARefusalStaysOpenOnTheFieldOrTheDialogUntilTheFieldChanges(string field, bool onField)
        {
            var metadata = field is null ? null : new Dictionary<string, object> { [ErrorCodes.FieldKey] = field };
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (_, _) => Task.FromResult<ErrorOr<string>>(Error.Conflict(ErrorCodes.Conflict, "Taken.", metadata)));

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();
            var refused = (viewModel.IsOpen, viewModel.NameError?.Description, viewModel.DialogError?.Description);
            viewModel.Name = "Aurora";

            using (Assert.EnterMultipleScope())
            {
                Assert.That(refused, Is.EqualTo((true, onField ? "Taken." : null, onField ? null : "Taken.")));
                Assert.That(viewModel.NameError, Is.Null);
                Assert.That(viewModel.Errors, onField ? Is.Empty : Has.Count.EqualTo(1));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task VerifyAFailureBecomesAnUnavailableErrorAndOpeningAgainClearsIt(bool cancelledElsewhere)
        {
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (_, _) => cancelledElsewhere ? throw new OperationCanceledException() : throw new InvalidOperationException());

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();
            var failure = viewModel.DialogError;
            await viewModel.OpenEmptyCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(failure?.Code, Is.EqualTo(ErrorCodes.Unavailable));
                Assert.That(viewModel.IsOpen, Is.True);
                Assert.That(viewModel.Errors, Is.Empty);
            }
        }

        [Test]
        public async Task VerifyClosingIsRefusedWhileTheRequestRuns()
        {
            var pending = new TaskCompletionSource<ErrorOr<string>>();
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (_, _) => pending.Task);

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            var submit = viewModel.SubmitCommand.Execute().ToTask();
            var whileBusy = (viewModel.IsBusy, viewModel.CanClose, viewModel.CanSubmit);
            await viewModel.CloseCommand.Execute().ToTask();
            var openWhileBusy = viewModel.IsOpen;
            pending.SetResult(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));
            await submit;
            await viewModel.CloseCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(whileBusy, Is.EqualTo((true, false, false)));
                Assert.That(openWhileBusy, Is.True);
                Assert.That(viewModel.IsOpen, Is.False);
            }
        }

        [Test]
        public async Task VerifyASubmitExecutedDirectlySendsNothingWhileARequestRunsOrTheRuleRefuses()
        {
            var sends = 0;
            var pending = new TaskCompletionSource<ErrorOr<string>>();
            using var viewModel = new TestFormDialogViewModel(this.logger.Object, (_, _) =>
            {
                sends++;
                return pending.Task;
            });

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            var first = viewModel.SubmitCommand.Execute().ToTask();
            await viewModel.SubmitCommand.Execute().ToTask();
            var busyWhileFirstRuns = (viewModel.IsBusy, viewModel.CanClose);
            pending.SetResult(Error.Forbidden(ErrorCodes.Forbidden, "Refused."));
            await first;
            viewModel.Name = string.Empty;
            await viewModel.SubmitCommand.Execute().ToTask();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(sends, Is.EqualTo(1));
                Assert.That(busyWhileFirstRuns, Is.EqualTo((true, false)));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task VerifyDisposingCancelsTheRequestWhichShowsNothing(bool endsCancelled)
        {
            var cancellation = CancellationToken.None;
            var pending = new TaskCompletionSource<ErrorOr<string>>();
            var published = new List<string>();
            var viewModel = new TestFormDialogViewModel(this.logger.Object, (_, token) =>
            {
                cancellation = token;
                return pending.Task;
            });
            using var subscription = viewModel.Results.Subscribe(published.Add);

            await viewModel.OpenCommand.Execute("Orbiter").ToTask();
            _ = viewModel.SubmitCommand.Execute().Subscribe(_ => { }, _ => { });
            viewModel.Dispose();

            if (endsCancelled)
            {
                pending.SetCanceled(cancellation);
            }
            else
            {
                pending.SetResult("late");
            }

            await Task.Yield();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(cancellation.IsCancellationRequested, Is.True);
                Assert.That(viewModel.Errors, Is.Empty);
                Assert.That(published, Is.Empty);
                Assert.That(viewModel.IsOpen, Is.True);
            }
        }
    }
}
