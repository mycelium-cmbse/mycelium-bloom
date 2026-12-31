// ------------------------------------------------------------------------------------------------
// <copyright file="SettingsSectionViewModelBase.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Disposables;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;

    using ReactiveUI;

    /// <summary>
    /// Saves the changes of one card of the organization settings and keeps the settings last saved. A derived card says which
    /// values it shows and what it sends.
    /// </summary>
    public abstract partial class SettingsSectionViewModelBase : DisposableViewModel, ISettingsSectionViewModel
    {
        /// <summary>
        /// The error shown when a save fails for a reason that the service did not name. The cause is logged, not shown.
        /// </summary>
        private static readonly Error SaveFailed = Error.Unexpected(ErrorCodes.Unavailable, "The settings could not be saved. Try again later.");

        /// <summary>
        /// The identifier of the organization.
        /// </summary>
        private readonly Guid organizationId;

        /// <summary>
        /// The service that saves the settings.
        /// </summary>
        private readonly IOrganizationSettingsService settingsService;

        /// <summary>
        /// Receives the failure of a save.
        /// </summary>
        private readonly ILogger logger;

        /// <summary>
        /// Cancels the save in progress when the page closes.
        /// </summary>
        private readonly CancellationDisposable disposal = new();

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsSectionViewModelBase" /> class.
        /// </summary>
        /// <param name="context">The context of the page, which holds the organization.</param>
        /// <param name="settings">The settings read by the page.</param>
        /// <param name="settingsService">The service that saves the settings.</param>
        /// <param name="logger">Receives the failure of a save.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        protected SettingsSectionViewModelBase(IOrganizationContextViewModel context, OrganizationSettings settings, IOrganizationSettingsService settingsService, ILogger logger)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(logger);

            this.organizationId = context.Organization.Id;
            this.Saved = settings;
            this.settingsService = settingsService;
            this.logger = logger;
            this.Disposables.Add(this.disposal);
        }

        /// <summary>
        /// Gets a value indicating whether a change is being saved.
        /// </summary>
        public bool IsBusy
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the errors of the last save. The list is empty when it succeeded.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Gets the settings last saved.
        /// </summary>
        protected OrganizationSettings Saved
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Forgets the errors of the last save.
        /// </summary>
        protected void ClearErrors()
        {
            this.Errors = [];
        }

        /// <summary>
        /// Logs the unexpected failure of a command of the card.
        /// </summary>
        /// <param name="exception">The failure.</param>
        protected void LogCommandFailure(Exception exception)
        {
            LogSaveFailure(this.logger, exception);
        }

        /// <summary>
        /// Saves a change, and keeps the settings that the service returns or the errors it answers with.
        /// </summary>
        /// <param name="request">The values to change.</param>
        /// <param name="cancellationToken">The token that cancels the save.</param>
        /// <returns>A value indicating whether the change is saved.</returns>
        protected async Task<bool> SaveAsync(UpdateOrganizationSettingsRequest request, CancellationToken cancellationToken)
        {
            using var save = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.disposal.Token);
            this.ClearErrors();
            this.IsBusy = true;

            try
            {
                var result = await this.settingsService.UpdateSettingsAsync(this.organizationId, request, save.Token);
                save.Token.ThrowIfCancellationRequested();

                if (result.IsError)
                {
                    LogSaveRefusal(this.logger, result.FirstError.Code);
                    this.Errors = result.Errors;
                    return false;
                }

                this.Saved = result.Value;
                return true;
            }
            catch (OperationCanceledException) when (save.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception exception)
            {
                LogSaveFailure(this.logger, exception);
                this.Errors = [SaveFailed];
                return false;
            }
            finally
            {
                this.IsBusy = false;
            }
        }

        /// <summary>
        /// Logs a save that threw.
        /// </summary>
        /// <param name="logger">Receives the entry.</param>
        /// <param name="exception">The failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The settings of the organization could not be saved.")]
        private static partial void LogSaveFailure(ILogger logger, Exception exception);

        /// <summary>
        /// Logs a save that the service refused.
        /// </summary>
        /// <param name="logger">Receives the entry.</param>
        /// <param name="code">The code of the refusal.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "A change of the organization settings was refused: {Code}.")]
        private static partial void LogSaveRefusal(ILogger logger, string code);
    }
}
