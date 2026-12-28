// ------------------------------------------------------------------------------------------------
// <copyright file="FormDialogViewModelBase{TSubject,TResult}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Runs the sequence of a dialog that opens on one row, such as a project to archive or a member whose role changes: the
    /// row is remembered, what the previous opening left is cleared, then the dialog opens.
    /// </summary>
    /// <typeparam name="TSubject">The type of the row that the dialog acts on.</typeparam>
    /// <typeparam name="TResult">The type of what the request returns.</typeparam>
    public abstract class FormDialogViewModelBase<TSubject, TResult> : FormDialogViewModelBase<TResult>, IFormDialogViewModel<TSubject, TResult>
        where TSubject : class
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="FormDialogViewModelBase{TSubject, TResult}" /> class.
        /// </summary>
        /// <param name="logger">The logger that receives the failures and the refusals of the request.</param>
        /// <param name="action">The name of the action in the words of the logs, such as "project archiving".</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="logger" /> or <paramref name="action" /> is <see langword="null" />.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="action" /> is empty or white space.</exception>
        protected FormDialogViewModelBase(ILogger logger, string action)
            : base(logger, action)
        {
            this.OpenCommand = ReactiveCommand.Create<TSubject>(this.OpenOn);
            this.Disposables.Add(this.OpenCommand);
            this.LogFailuresOf(this.OpenCommand);
        }

        /// <summary>
        /// Gets the row that the dialog acts on, or <see langword="null" /> before it is opened.
        /// </summary>
        public TSubject Subject
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that opens the dialog on a row.
        /// </summary>
        public ReactiveCommand<TSubject, RxVoid> OpenCommand { get; }

        /// <summary>
        /// Remembers the row, then clears what the previous opening left and opens the dialog.
        /// </summary>
        /// <param name="subject">The row.</param>
        private void OpenOn(TSubject subject)
        {
            ArgumentNullException.ThrowIfNull(subject);

            this.Subject = subject;
            this.Open();
        }
    }
}
