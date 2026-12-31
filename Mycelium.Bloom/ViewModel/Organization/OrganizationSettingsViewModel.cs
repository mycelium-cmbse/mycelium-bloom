// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationSettingsViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive;
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Extensions;
    using Mycelium.Bloom.Model;

    using ReactiveUI;

    using RxVoid = ReactiveUI.Primitives.RxVoid;

    /// <summary>
    /// Reads the settings of an organization once and builds the cards that edit them.
    /// </summary>
    public sealed partial class OrganizationSettingsViewModel : DisposableViewModel, IOrganizationSettingsViewModel
    {
        /// <summary>
        /// The error shown when the read fails for a reason that the service did not name. The cause is logged, not shown.
        /// </summary>
        private static readonly Error LoadFailed = Error.Unexpected(ErrorCodes.Unavailable, "The settings of this organization could not be loaded. Try again later.");

        /// <summary>
        /// The identifier of the organization.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// The service that reads the settings.
        /// </summary>
        private readonly IOrganizationSettingsService settingsService;

        /// <summary>
        /// Builds the cards.
        /// </summary>
        private readonly SettingsSectionFactories sections;

        /// <summary>
        /// Receives the failure of the read.
        /// </summary>
        private readonly ILogger<OrganizationSettingsViewModel> logger;

        /// <summary>
        /// Holds the read in progress, so that a new one or the disposal cancels it.
        /// </summary>
        private readonly SerialDisposable load = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="OrganizationSettingsViewModel" /> class and starts reading the settings.
        /// </summary>
        /// <param name="context">The context of the page, which holds the organization.</param>
        /// <param name="settingsService">The service that reads the settings.</param>
        /// <param name="sections">Builds the cards.</param>
        /// <param name="logger">Receives the failure of the read.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public OrganizationSettingsViewModel(IOrganizationContextViewModel context, IOrganizationSettingsService settingsService, SettingsSectionFactories sections, ILogger<OrganizationSettingsViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(sections);
            ArgumentNullException.ThrowIfNull(logger);

            this.organizationId = context.Organization.Id;
            this.settingsService = settingsService;
            this.sections = sections;
            this.logger = logger;
            this.RetryCommand = ReactiveCommand.Create(this.Retry, this.WhenAnyValue(viewModel => viewModel.IsBusy, busy => !busy));
            this.Disposables.AddRange([this.load, this.RetryCommand, this.RetryCommand.ThrownExceptions.Subscribe(this.LogLoadFailure)]);
            this.BeginLoad();
        }

        /// <summary>
        /// Gets a value indicating whether the settings are being read.
        /// </summary>
        public bool IsBusy
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = true;

        /// <summary>
        /// Gets the errors of the last read. The list is empty when it succeeded.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets the policies, or <see langword="null" /> until the settings are read.
        /// </summary>
        public IOrganizationPoliciesViewModel Policies
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the project defaults, or <see langword="null" /> until the settings are read.
        /// </summary>
        public IProjectDefaultsViewModel ProjectDefaults
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the command that reads the settings again after a failure.
        /// </summary>
        public ReactiveCommand<RxVoid, RxVoid> RetryCommand { get; }

        /// <summary>
        /// Logs a read that threw.
        /// </summary>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The settings of the organization could not be loaded.")]
        private partial void LogLoadFailure(Exception exception);

        /// <summary>
        /// Logs a read that the service refused.
        /// </summary>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The settings of the organization could not be loaded: {Code}.")]
        private partial void LogLoadRefusal(string code);

        /// <summary>
        /// Reads the settings again, only after a read that failed, so that a card being edited is never replaced.
        /// </summary>
        private void Retry()
        {
            if (this.Errors.Count > 0)
            {
                this.BeginLoad();
            }
        }

        /// <summary>
        /// Starts reading the settings and cancels the read in progress.
        /// </summary>
        private void BeginLoad()
        {
            this.load.Disposable = Observable.Return(Unit.Default).LoadLatest((_, cancellationToken) => this.LoadAsync(cancellationToken)).Subscribe();
        }

        /// <summary>
        /// Reads the settings, and shows the cards or the errors.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the read.</param>
        /// <returns>A task that completes when the read ended.</returns>
        private async Task LoadAsync(CancellationToken cancellationToken)
        {
            this.IsBusy = true;
            this.Errors = [];

            try
            {
                var result = await this.settingsService.GetSettingsAsync(this.organizationId, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (result.IsError)
                {
                    this.LogLoadRefusal(result.FirstError.Code);
                    this.Errors = result.Errors;
                    return;
                }

                this.ShowSections(result.Value);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                this.LogLoadFailure(exception);
                this.Errors = [LoadFailed];
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    this.IsBusy = false;
                }
            }
        }

        /// <summary>
        /// Builds the cards, which the page disposes with itself.
        /// </summary>
        /// <param name="settings">The settings read.</param>
        private void ShowSections(OrganizationSettings settings)
        {
            this.Policies = this.sections.Policies(settings);
            this.Disposables.Add(this.Policies);
            this.ProjectDefaults = this.sections.ProjectDefaults(settings);
            this.Disposables.Add(this.ProjectDefaults);
        }
    }
}
