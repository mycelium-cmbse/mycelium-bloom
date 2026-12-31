// ------------------------------------------------------------------------------------------------
// <copyright file="TestKeyedListLoadingViewModel.cs" company="Starion Group S.A.">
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
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Mycelium.Bloom.ViewModel;

    public sealed record Widget(int Id, string Name);

    internal sealed class TestKeyedListLoadingViewModel : ListLoadingViewModel<Widget, int>
    {
        private readonly Func<CancellationToken, Task<ErrorOr<IReadOnlyList<Widget>>>> load;

        public TestKeyedListLoadingViewModel(ILogger logger, Func<CancellationToken, Task<ErrorOr<IReadOnlyList<Widget>>>> load)
            : base("widgets", logger, widget => widget.Id)
        {
            this.load = load;
            this.BeginLoad();
        }

        public void Reload() => this.BeginLoad();

        public void Replace(Widget widget) => this.ReplaceRow(widget);

        public void Remove(int id) => this.RemoveRow(id);

        public void Insert(Widget widget) => this.InsertLoadedRow(widget);

        public Widget Find(int id) => this.FindRow(id);

        public TestFormDialogViewModel Attach(Func<TestFormDialogViewModel> create) => this.AttachDialog<TestFormDialogViewModel, string>(create, name => this.Insert(new Widget(0, name)));

        public IFormDialogViewModel<Widget, int> AttachRow(Func<IFormDialogViewModel<Widget, int>> create) => this.AttachRowDialog<IFormDialogViewModel<Widget, int>, int>(create, this.Remove);

        protected override Task<ErrorOr<IReadOnlyList<Widget>>> LoadRowsAsync(CancellationToken cancellationToken)
        {
            return this.load(cancellationToken);
        }
    }
}
