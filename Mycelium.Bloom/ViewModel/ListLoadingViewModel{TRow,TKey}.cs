// ------------------------------------------------------------------------------------------------
// <copyright file="ListLoadingViewModel{TRow,TKey}.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel
{
    using System.Reactive.Linq;

    using DynamicData;

    using ErrorOr;

    using ReactiveUI;

    /// <summary>
    /// Loads a list whose rows have a key, and updates one row in place after an action: it replaces or removes a row by its
    /// key and inserts a created row at the top once the list is loaded. A derived list only maps the result of an action to a
    /// row, and attaches the dialogs whose results update it.
    /// </summary>
    /// <typeparam name="TRow">The type of the rows of the list.</typeparam>
    /// <typeparam name="TKey">The type of the key of a row.</typeparam>
    public abstract class ListLoadingViewModel<TRow, TKey> : ListLoadingViewModel<TRow>
        where TRow : class
    {
        /// <summary>
        /// Reads the key of a row.
        /// </summary>
        private readonly Func<TRow, TKey> keySelector;

        /// <summary>
        /// Initializes a new instance of the <see cref="ListLoadingViewModel{TRow, TKey}" /> class.
        /// </summary>
        /// <param name="listName">The name of the list in the words of the logs and of the failure.</param>
        /// <param name="logger">The logger that receives a failure to load the list.</param>
        /// <param name="keySelector">Reads the key of a row.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="listName" /> is empty or white space.</exception>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        protected ListLoadingViewModel(string listName, ILogger logger, Func<TRow, TKey> keySelector)
            : base(listName, logger)
        {
            ArgumentNullException.ThrowIfNull(keySelector);

            this.keySelector = keySelector;
        }

        /// <summary>
        /// Replaces the row that has the key of the given row; does nothing when no row has it.
        /// </summary>
        /// <param name="row">The new row.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="row" /> is <see langword="null" />.</exception>
        protected void ReplaceRow(TRow row)
        {
            ArgumentNullException.ThrowIfNull(row);

            if (this.FindRow(this.keySelector(row)) is { } previous)
            {
                this.Source.Replace(previous, row);
            }
        }

        /// <summary>
        /// Removes the row that has the key; does nothing when no row has it.
        /// </summary>
        /// <param name="key">The key of the row.</param>
        protected void RemoveRow(TKey key)
        {
            if (this.FindRow(key) is { } previous)
            {
                this.Source.Remove(previous);
            }
        }

        /// <summary>
        /// Inserts a created row at the top of the list, only once the list is loaded: a list still loading or that failed
        /// shows the row with the next load.
        /// </summary>
        /// <param name="row">The created row.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="row" /> is <see langword="null" />.</exception>
        protected void InsertLoadedRow(TRow row)
        {
            ArgumentNullException.ThrowIfNull(row);

            if (!this.IsBusy && this.Errors.Count == 0)
            {
                this.Source.Insert(0, row);
            }
        }

        /// <summary>
        /// Creates a dialog that the list owns and passes each of its results to the list, both disposed with the list.
        /// </summary>
        /// <typeparam name="TDialog">The type of the dialog.</typeparam>
        /// <typeparam name="TResult">The type of what the dialog returns.</typeparam>
        /// <param name="create">Creates the dialog.</param>
        /// <param name="onResult">Updates the list with a result of the dialog.</param>
        /// <returns>The dialog.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        protected TDialog AttachDialog<TDialog, TResult>(Func<TDialog> create, Action<TResult> onResult)
            where TDialog : IFormDialogViewModel<TResult>
        {
            ArgumentNullException.ThrowIfNull(create);
            ArgumentNullException.ThrowIfNull(onResult);

            var dialog = create();
            this.Disposables.AddRange([dialog, dialog.Results.Subscribe(onResult)]);
            return dialog;
        }

        /// <summary>
        /// Creates a dialog that acts on a row, as <see cref="AttachDialog{TDialog, TResult}" /> does. When the service answers
        /// that the row no longer exists, because it changed elsewhere, the dialog closes and the list loads again so that the
        /// row leaves.
        /// </summary>
        /// <typeparam name="TDialog">The type of the dialog.</typeparam>
        /// <typeparam name="TResult">The type of what the dialog returns.</typeparam>
        /// <param name="create">Creates the dialog.</param>
        /// <param name="onResult">Updates the list with a result of the dialog.</param>
        /// <returns>The dialog.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        protected TDialog AttachRowDialog<TDialog, TResult>(Func<TDialog> create, Action<TResult> onResult)
            where TDialog : IFormDialogViewModel<TRow, TResult>
        {
            var dialog = this.AttachDialog(create, onResult);
            IFormDialogViewModel form = dialog;
            this.Disposables.Add(form.WhenAnyValue(model => model.DialogError, model => model.IsBusy, (error, busy) => !busy && error is { Type: ErrorType.NotFound }).Where(gone => gone).Subscribe(_ => this.CloseAndReload(form)));
            return dialog;
        }

        /// <summary>
        /// Finds the row that has the key, so that a derived list reads the current row without comparing keys itself.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The row, or <see langword="null" /> when no row has the key.</returns>
        protected TRow FindRow(TKey key)
        {
            return this.Source.Items.FirstOrDefault(row => EqualityComparer<TKey>.Default.Equals(this.keySelector(row), key));
        }

        /// <summary>
        /// Closes the dialog of a row that no longer exists and loads the list again.
        /// </summary>
        /// <param name="dialog">The dialog.</param>
        private void CloseAndReload(IFormDialogViewModel dialog)
        {
            dialog.CloseCommand.Execute().Subscribe();
            this.BeginLoad();
        }
    }
}
