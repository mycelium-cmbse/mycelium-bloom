// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogViewModelBase{TResult}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    using ErrorOr;

    using Mycelium.Bloom.Core;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Runs the sequence that every dialog sending a form shares: opening, the submit command gated by the rule of the dialog,
    /// the busy state, failures and refusals kept and logged, the field errors told apart from the dialog error, the results
    /// published and the dialog closed. A derived dialog supplies its inputs, its rule and its request, nothing else.
    /// </summary>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public abstract partial class FormDialogViewModelBase<TResult> : DisposableViewModel, IFormDialogViewModel<TResult>
    {
        /// <summary>
        /// The stream of what the accepted requests returned.
        /// </summary>
        private readonly Subject<TResult> results = new();

        /// <summary>
        /// Cancels the running request when the dialog is disposed.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// The fields that show their own errors, so that the dialog error leaves them out.
        /// </summary>
        private readonly HashSet<string> fields = new(StringComparer.Ordinal);

        /// <summary>
        /// The fields in which the person has typed since the dialog opened, whose text is checked.
        /// </summary>
        private readonly HashSet<string> touchedFields = new(StringComparer.Ordinal);

        /// <summary>
        /// Receives the failures and the refusals of the request.
        /// </summary>
        private readonly ILogger logger;

        /// <summary>
        /// The name of the action in the words of the logs, such as "project creation".
        /// </summary>
        private readonly string action;

        /// <summary>
        /// Holds the first error that no field shows.
        /// </summary>
        private readonly ObservableAsPropertyHelper<Error?> dialogError;

        /// <summary>
        /// Holds whether a request runs.
        /// </summary>
        private ObservableAsPropertyHelper<bool> isBusy;

        /// <summary>
        /// Holds whether the form can be sent now.
        /// </summary>
        private ObservableAsPropertyHelper<bool> canSubmit;

        /// <summary>
        /// Holds whether the dialog can be closed now.
        /// </summary>
        private ObservableAsPropertyHelper<bool> canClose;

        /// <summary>
        /// Holds the last value of the rule of the dialog, which the submit checks again.
        /// </summary>
        private bool ruleAllows;

        /// <summary>
        /// Holds whether a request is being sent, so that a second submit waits for none and sends nothing.
        /// </summary>
        private bool isSending;

        /// <summary>
        /// Initializes a new instance of the <see cref="FormDialogViewModelBase{TResult}" /> class. The derived dialog calls
        /// <see cref="InitializeCommands" /> last in its constructor, once the state that its rule reads is ready.
        /// </summary>
        /// <param name="logger">The logger that receives the failures and the refusals of the request.</param>
        /// <param name="action">The name of the action in the words of the logs, such as "project creation".</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="logger" /> or <paramref name="action" /> is <see langword="null" />.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="action" /> is empty or white space.</exception>
        protected FormDialogViewModelBase(ILogger logger, string action)
        {
            ArgumentNullException.ThrowIfNull(logger);
            ArgumentException.ThrowIfNullOrWhiteSpace(action);

            this.logger = logger;
            this.action = action;
            this.dialogError = this.WhenAnyValue(viewModel => viewModel.Errors)
                .Select(errors => errors.Where(error => error.Field is not { } field || !this.fields.Contains(field)).Select(error => (Error?)error).FirstOrDefault())
                .ToProperty(this, viewModel => viewModel.DialogError, scheduler: ImmediateSequencer.Instance);
            this.Disposables.AddRange([this.disposal, this.results, this.dialogError]);
        }

        /// <summary>
        /// Gets a value indicating whether the dialog is open.
        /// </summary>
        public bool IsOpen
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether a request runs.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when the derived dialog did not call <see cref="InitializeCommands" />.</exception>
        public bool IsBusy => Initialized(this.isBusy).Value;

        /// <summary>
        /// Gets why the last request was refused or failed, or an empty list.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            protected set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets the first error that no field of the dialog shows, or <see langword="null" />.
        /// </summary>
        public Error? DialogError => this.dialogError.Value;

        /// <summary>
        /// Gets a value indicating whether the form can be sent now.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when the derived dialog did not call <see cref="InitializeCommands" />.</exception>
        public bool CanSubmit => Initialized(this.canSubmit).Value;

        /// <summary>
        /// Gets a value indicating whether the dialog can be closed now.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown when the derived dialog did not call <see cref="InitializeCommands" />.</exception>
        public bool CanClose => Initialized(this.canClose).Value;

        /// <summary>
        /// Gets the command that sends the form.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> SubmitCommand { get; private set; }

        /// <summary>
        /// Gets the command that closes the dialog without sending it; it cannot run while a request runs.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> CloseCommand { get; private set; }

        /// <summary>
        /// Gets the stream of what the accepted requests returned, published before the dialog closes.
        /// </summary>
        public IObservable<TResult> Results => this.results.AsObservable();

        /// <summary>
        /// Gets the token that is cancelled when the dialog is disposed, which a dialog that reads data on opening links its
        /// read to instead of owning a second cancellation.
        /// </summary>
        protected CancellationToken DisposalToken => this.disposal.Token;

        /// <summary>
        /// Creates the submit and close commands and their flags. A derived dialog calls it last in its constructor.
        /// </summary>
        /// <param name="canSubmitRule">The rule of the dialog that tells whether its inputs can be sent.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="canSubmitRule" /> is <see langword="null" />.</exception>
        protected void InitializeCommands(IObservable<bool> canSubmitRule)
        {
            ArgumentNullException.ThrowIfNull(canSubmitRule);

            this.Disposables.Add(canSubmitRule.Subscribe(allowed => this.ruleAllows = allowed));
            this.SubmitCommand = ReactiveCommand.CreateFromTask(this.SubmitAsync, canSubmitRule);
            this.isBusy = this.SubmitCommand.IsExecuting.ToProperty(this, viewModel => viewModel.IsBusy, scheduler: ImmediateSequencer.Instance);
            this.canSubmit = this.SubmitCommand.CanExecute.ToProperty(this, viewModel => viewModel.CanSubmit, scheduler: ImmediateSequencer.Instance);
            this.CloseCommand = ReactiveCommand.Create(this.Close, this.WhenAnyValue(viewModel => viewModel.IsBusy, busy => !busy));
            this.canClose = this.CloseCommand.CanExecute.ToProperty(this, viewModel => viewModel.CanClose, scheduler: ImmediateSequencer.Instance);
            this.Disposables.AddRange([this.SubmitCommand, this.isBusy, this.canSubmit, this.CloseCommand, this.canClose]);
            this.LogFailuresOf(this.SubmitCommand, this.CloseCommand);
        }

        /// <summary>
        /// Gives a state derived from the commands, or names the missing call to <see cref="InitializeCommands" /> instead of
        /// failing with a <see cref="NullReferenceException" /> at the first binding.
        /// </summary>
        /// <param name="helper">The state derived from the commands.</param>
        /// <returns>The state.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the derived dialog did not call <see cref="InitializeCommands" />.</exception>
        private static ObservableAsPropertyHelper<bool> Initialized(ObservableAsPropertyHelper<bool> helper)
        {
            return helper ?? throw new InvalidOperationException($"{nameof(InitializeCommands)} must be called last by the constructor of the dialog.");
        }

        /// <summary>
        /// Creates the command that opens a dialog that acts on no row, disposed with the dialog.
        /// </summary>
        /// <returns>The command.</returns>
        protected ReactiveCommand<RxVoid, RxVoid> CreateOpenCommand()
        {
            var command = ReactiveCommand.Create(this.Open);
            this.Disposables.Add(command);
            this.LogFailuresOf(command);
            return command;
        }

        /// <summary>
        /// Logs the failures of commands of the dialog, so that none of them is lost.
        /// </summary>
        /// <param name="commands">The commands.</param>
        protected void LogFailuresOf(params IHandleObservableErrors[] commands)
        {
            this.Disposables.Add(commands.Select(command => command.ThrownExceptions).Merge().Subscribe(exception => LogFailure(this.logger, this.action, exception)));
        }

        /// <summary>
        /// Gets the first error of a field, cleared as soon as the input of that field changes. The dialog error leaves out the
        /// errors of a field read this way.
        /// </summary>
        /// <typeparam name="TInput">The type of the input of the field.</typeparam>
        /// <param name="field">The name of the field, as written in the error metadata.</param>
        /// <param name="input">The changes of the input of the field.</param>
        /// <returns>The first error of the field, or <see langword="null" />.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="field" /> is empty or white space.</exception>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="field" /> or <paramref name="input" /> is <see langword="null" />.</exception>
        protected IObservable<Error?> FieldError<TInput>(string field, IObservable<TInput> input)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(field);
            ArgumentNullException.ThrowIfNull(input);

            this.fields.Add(field);
            this.Disposables.Add(input.Skip(1).Subscribe(_ => this.Errors = [.. this.Errors.Where(error => error.Field != field)]));
            return this.WhenAnyValue(viewModel => viewModel.Errors).Select(errors => errors.Where(error => error.Field == field).Select(error => (Error?)error).FirstOrDefault());
        }

        /// <summary>
        /// Gets the first error of a text field: the refusal of the service, or the check of the text once the person has started
        /// typing, so that a dialog that just opened shows no error.
        /// </summary>
        /// <param name="field">The name of the field, as written in the error metadata.</param>
        /// <param name="typed">The changes of the text of the field.</param>
        /// <param name="check">Gives the error of a trimmed text, or <see langword="null" /> when it is accepted.</param>
        /// <returns>The first error of the field, or <see langword="null" />.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="field" /> is empty or white space.</exception>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        protected IObservable<Error?> TypedFieldError(string field, IObservable<string> typed, Func<string, Error?> check)
        {
            ArgumentNullException.ThrowIfNull(check);

            return this.FieldError(field, typed).CombineLatest(typed, this.WhenAnyValue(viewModel => viewModel.IsOpen), (refusal, text, _) => refusal ?? this.CheckTyped(field, text, check));
        }

        /// <summary>
        /// Clears what the previous opening left in the inputs, before the dialog opens again. Nothing by default.
        /// </summary>
        protected virtual void Reset()
        {
        }

        /// <summary>
        /// Sends the request of the dialog.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>What the request returned, or the errors that tell why it was refused.</returns>
        protected abstract Task<ErrorOr<TResult>> SendAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Clears the errors and the inputs of the previous opening, then opens the dialog.
        /// </summary>
        protected void Open()
        {
            this.Errors = [];
            this.touchedFields.Clear();
            this.Reset();
            this.IsOpen = true;
        }

        /// <summary>
        /// Checks the text of a field, once the person has typed in it.
        /// </summary>
        /// <param name="field">The name of the field.</param>
        /// <param name="text">The text of the field.</param>
        /// <param name="check">Gives the error of a trimmed text.</param>
        /// <returns>The error of the text, or <see langword="null" /> while it is accepted or untouched.</returns>
        private Error? CheckTyped(string field, string text, Func<string, Error?> check)
        {
            if (text.Length > 0)
            {
                this.touchedFields.Add(field);
            }

            return this.touchedFields.Contains(field) ? check(text.Trim()) : null;
        }

        /// <summary>
        /// Closes the dialog, unless a request runs: this is the one place that keeps a busy dialog open, also when the view
        /// asks to close it from the keyboard or the overlay.
        /// </summary>
        private void Close()
        {
            if (!this.IsBusy)
            {
                this.IsOpen = false;
            }
        }

        /// <summary>
        /// Logs a request that failed without an answer.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="action">The name of the action.</param>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The {Action} failed.")]
        private static partial void LogFailure(ILogger logger, string action, Exception exception);

        /// <summary>
        /// Logs the error code of a refused request.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="action">The name of the action.</param>
        /// <param name="code">The code of the error.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The {Action} was refused: {Code}.")]
        private static partial void LogRefusal(ILogger logger, string action, string code);

        /// <summary>
        /// Sends the form once at a time and only while the rule of the dialog allows it, because executing the command
        /// directly, as a double click or the Enter key can, does not check its rule.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the answer is shown, or at once when the form cannot be sent.</returns>
        private async Task SubmitAsync(CancellationToken cancellationToken)
        {
            if (this.isSending || !this.ruleAllows)
            {
                return;
            }

            this.isSending = true;

            try
            {
                await this.SendAndShowAsync(cancellationToken);
            }
            finally
            {
                this.isSending = false;
            }
        }

        /// <summary>
        /// Sends the form: a cancelled request ends silently, a failure or a refusal is kept in <see cref="Errors" /> and the
        /// dialog stays open, and a result is published before the dialog closes.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the answer is shown.</returns>
        private async Task SendAndShowAsync(CancellationToken cancellationToken)
        {
            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.DisposalToken);
            this.Errors = [];
            ErrorOr<TResult> result;

            try
            {
                result = await this.SendAsync(request.Token);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailure(this.logger, this.action, exception);
                result = Error.Unexpected(ErrorCodes.Unavailable, "The request failed.");
            }

            if (request.IsCancellationRequested)
            {
                return;
            }

            if (result.IsError)
            {
                LogRefusal(this.logger, this.action, result.FirstError.Code);
                this.Errors = result.Errors;
                return;
            }

            this.results.OnNext(result.Value);
            this.IsOpen = false;
        }
    }
}
