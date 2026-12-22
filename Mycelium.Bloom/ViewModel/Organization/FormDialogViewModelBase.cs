// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogViewModelBase.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Disposables;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;

    using ReactiveUI;

    /// <summary>
    /// Holds what the dialogs that send a form have in common: opening and closing, the busy state, the refusal and the
    /// stream of the results. A dialog that is submitting cannot be closed, a refusal keeps it open and a result closes it.
    /// </summary>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public abstract class FormDialogViewModelBase<TResult> : DisposableViewModel, IFormDialogViewModel
    {
        /// <summary>
        /// The error kept when the request failed without an answer of the service.
        /// </summary>
        private static readonly Error RequestFailed = Error.Unexpected(ErrorCodes.Unavailable, "The request failed.");

        /// <summary>
        /// The stream of the results of the requests.
        /// </summary>
        private readonly Subject<TResult> results = new();

        /// <summary>
        /// Cancels the running request when the dialog is disposed.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="FormDialogViewModelBase{TResult}" /> class.
        /// </summary>
        protected FormDialogViewModelBase()
        {
            this.Disposables.AddRange([this.disposal, this.results]);
        }

        /// <inheritdoc />
        public bool IsOpen
        {
            get;
            set
            {
                if (value || !this.IsBusy)
                {
                    this.RaiseAndSetIfChanged(ref field, value);
                }
            }
        }

        /// <inheritdoc />
        public bool IsBusy
        {
            get;
            protected set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <inheritdoc />
        public IReadOnlyList<Error> Errors
        {
            get;
            protected set
            {
                this.RaiseAndSetIfChanged(ref field, value);
                this.DialogError = value.Where(error => !this.IsShownAtField(error)).Select(error => (Error?)error).FirstOrDefault();
            }
        } = [];

        /// <inheritdoc />
        public Error? DialogError
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the stream of the results, which a derived class exposes under the name of its result.
        /// </summary>
        protected IObservable<TResult> Results => this.results.AsObservable();

        /// <summary>
        /// Gets the token that is cancelled when the dialog is disposed.
        /// </summary>
        protected CancellationToken DisposalToken => this.disposal.Token;

        /// <summary>
        /// Gets a value indicating whether the form can be sent now.
        /// </summary>
        protected abstract bool CanSubmit { get; }

        /// <summary>
        /// Tells whether a field of the dialog shows an error, so that the dialog does not show it a second time. No field shows
        /// an error unless a derived class with fields says so: an error about a field the dialog lacks is shown for the dialog.
        /// </summary>
        /// <param name="error">The error.</param>
        /// <returns><see langword="true" /> when a field of the dialog shows the error.</returns>
        protected virtual bool IsShownAtField(Error error)
        {
            return false;
        }

        /// <summary>
        /// Handles the refusal of a request once it is kept in the errors; a derived class overrides it to log it.
        /// </summary>
        /// <param name="error">The first error of the refusal.</param>
        protected virtual void HandleRefusal(Error error)
        {
        }

        /// <summary>
        /// Sends the form: a second call while a request runs does nothing, a cancelled request ends silently, a failure or a
        /// refusal is kept in <see cref="Errors" /> and the dialog stays open, and a result is published before the dialog closes.
        /// </summary>
        /// <param name="send">Sends the request.</param>
        /// <param name="logFailure">Logs a failure that came without an answer.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>A task that completes when the answer is shown.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="send" /> or <paramref name="logFailure" /> is <see langword="null" />.</exception>
        protected async Task SubmitAsync(Func<CancellationToken, Task<ErrorOr<TResult>>> send, Action<Exception> logFailure, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(send);
            ArgumentNullException.ThrowIfNull(logFailure);

            if (this.IsBusy || !this.CanSubmit)
            {
                return;
            }

            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.disposal.Token);
            this.IsBusy = true;
            this.Errors = [];
            ErrorOr<TResult> result;

            try
            {
                result = await send(request.Token);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
                this.IsBusy = false;
                return;
            }
            catch (Exception exception)
            {
                logFailure(exception);
                result = RequestFailed;
            }

            this.IsBusy = false;

            if (request.IsCancellationRequested)
            {
                return;
            }

            if (result.IsError)
            {
                this.Errors = result.Errors;
                this.HandleRefusal(result.FirstError);
                return;
            }

            this.results.OnNext(result.Value);
            this.IsOpen = false;
        }
    }
}
