// ------------------------------------------------------------------------------------------------
// <copyright file="TestFormDialogViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Tests.ViewModel
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using ErrorOr;

    using Microsoft.Extensions.Logging;

    using Mycelium.Bloom.ViewModel;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    internal sealed class TestFormDialogViewModel : FormDialogViewModelBase<string, string>
    {
        private readonly Func<string, CancellationToken, Task<ErrorOr<string>>> send;

        private readonly ObservableAsPropertyHelper<Error?> nameError;

        public TestFormDialogViewModel(ILogger logger, Func<string, CancellationToken, Task<ErrorOr<string>>> send, bool initializeCommands = true)
            : base(logger, "rename")
        {
            this.send = send;
            this.nameError = this.FieldError("name", this.WhenAnyValue(viewModel => viewModel.Name)).ToProperty(this, viewModel => viewModel.NameError, scheduler: ImmediateSequencer.Instance);
            this.OpenEmptyCommand = this.CreateOpenCommand();
            this.Disposables.Add(this.nameError);
            if (initializeCommands)
            {
                this.InitializeCommands(this.WhenAnyValue(viewModel => viewModel.Name, name => !string.IsNullOrWhiteSpace(name)));
            }
        }

        public string Name
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        public Error? NameError => this.nameError.Value;

        public ReactiveCommand<RxVoid, RxVoid> OpenEmptyCommand { get; }

        protected override void Reset()
        {
            this.Name = this.Subject;
        }

        protected override Task<ErrorOr<string>> SendAsync(CancellationToken cancellationToken)
        {
            return this.send(this.Name, cancellationToken);
        }
    }
}
