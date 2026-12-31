// ------------------------------------------------------------------------------------------------
// <copyright file="OrganizationContextViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Organization
{
    using System.Reactive.Linq;

    using ErrorOr;

    using Mycelium.Bloom.Core;
    using Mycelium.Bloom.Core.Organization;
    using Mycelium.Bloom.Model;
    using Mycelium.Bloom.Model.Enum;
    using Mycelium.SDK.POCO;

    using ReactiveUI;

    using Organization = Mycelium.SDK.POCO.Organization;

    /// <summary>
    /// Resolves the account, the organization and the capabilities designated by the location that the layout sets,
    /// and keeps them up to date when the location changes. Moving to another page of the same organization, or of the
    /// installation administration, does not resolve it again.
    /// </summary>
    public sealed partial class OrganizationContextViewModel : DisposableViewModel, IOrganizationContextViewModel
    {
        /// <summary>
        /// Provides the account, the organization context and the Installation Administrator role.
        /// </summary>
        private readonly IOrganizationContextService contextService;

        /// <summary>
        /// Reports the failures that the services did not return as errors.
        /// </summary>
        private readonly ILogger<OrganizationContextViewModel> logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrganizationContextViewModel" /> class.
        /// </summary>
        /// <param name="contextService">The service that provides the account and the organization context.</param>
        /// <param name="logger">The logger that reports unexpected failures.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is <see langword="null" />.</exception>
        public OrganizationContextViewModel(IOrganizationContextService contextService, ILogger<OrganizationContextViewModel> logger)
        {
            ArgumentNullException.ThrowIfNull(contextService);
            ArgumentNullException.ThrowIfNull(logger);

            this.contextService = contextService;
            this.logger = logger;
            this.IsLoading = true;

            // The resolution is keyed on the account or organization, not on the page: the loaded data is combined
            // with the latest location, so a page change only re-evaluates the page rules. A null location resets the
            // context, so that coming back to the same organization loads it again.
            this.Disposables.Add(this.WhenAnyValue(viewModel => viewModel.Location)
                .Publish(locations => locations
                    .DistinctUntilChanged(location => (location?.Kind, location?.Slug))
                    .Select(this.Resolve)
                    .Switch()
                    .CombineLatest(locations, Compose))
                .Subscribe(this.Apply));
        }

        /// <summary>
        /// Gets or sets what the current browser location designates. It is <see langword="null" /> until the layout sets it
        /// and once the layout is disposed, which clears the context.
        /// </summary>
        public OrganizationLocation Location
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the current account, <see langword="null" /> until it is resolved.
        /// </summary>
        public User Account
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the designated organization, <see langword="null" /> until it is resolved or outside the organization pages.
        /// </summary>
        public Organization Organization
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets what the current account may do in the designated organization, <see langword="null" /> until it is
        /// resolved or outside the organization pages.
        /// </summary>
        public OrganizationCapabilities Capabilities
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets a value indicating whether the current account holds the Installation Administrator role, read with every location
        /// so that the account menu offers the installation administration on every page.
        /// </summary>
        public bool IsInstallationAdministrator
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>
        /// Gets the errors that prevented the resolution, empty while it loads and once it succeeded.
        /// </summary>
        public IReadOnlyList<Error> Errors
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>
        /// Combines what was loaded for an account or an organization with the latest location. Data loaded for
        /// another organization is never shown, a reset stays loading, and a page that the account may not open is not
        /// found.
        /// </summary>
        /// <param name="loaded">The latest resolution of an account or an organization.</param>
        /// <param name="location">The latest location.</param>
        /// <returns>The resolution to publish.</returns>
        private static OrganizationContextResolution Compose(OrganizationContextResolution loaded, OrganizationLocation location)
        {
            if (location is null || loaded.Location?.Kind != location.Kind || loaded.Location.Slug != location.Slug)
            {
                return OrganizationContextResolution.CreateLoading(location);
            }

            return !loaded.IsLoading && loaded.Errors.Count == 0 && !CanOpen(loaded, location)
                ? OrganizationContextResolution.CreateNotFound(location)
                : loaded;
        }

        /// <summary>
        /// Tells whether the account of a ready resolution may open the page of a location: an organization page by the
        /// capabilities of the account, an installation administration page by the Installation Administrator role. A page that the
        /// account may not open looks the same as a missing page, so that it cannot be probed and the installation administration is
        /// not revealed (SSS-IA-SEC-P5G).
        /// </summary>
        /// <param name="loaded">The ready resolution of the account or the organization.</param>
        /// <param name="location">The latest location.</param>
        /// <returns><see langword="true" /> when the account may open the page.</returns>
        private static bool CanOpen(OrganizationContextResolution loaded, OrganizationLocation location)
        {
            return location.Kind switch
            {
                OrganizationLocationKind.Installation => loaded.IsInstallationAdministrator,
                OrganizationLocationKind.Organization => loaded.Capabilities?.CanOpen(location.Section) ?? true,
                _ => true
            };
        }

        /// <summary>
        /// Reports a failure that no service returned as an error.
        /// </summary>
        /// <param name="exception">The unexpected failure.</param>
        [LoggerMessage(Level = LogLevel.Error, Message = "The organization context could not be resolved.")]
        private partial void LogResolutionFailure(Exception exception);

        /// <summary>
        /// Reports that the Installation Administrator role could not be read, because most pages stay usable without it.
        /// </summary>
        /// <param name="exception">The unexpected failure, or <see langword="null" /> when the service returned an error.</param>
        /// <param name="reason">The description of the failure.</param>
        [LoggerMessage(Level = LogLevel.Warning, Message = "The Installation Administrator role could not be read: {Reason}")]
        private partial void LogRoleFailure(Exception exception, string reason);

        /// <summary>
        /// Publishes a resolution to the properties of this ViewModel. The loading flag is published last so that the
        /// data it announces is already in place.
        /// </summary>
        /// <param name="resolution">The resolution to publish.</param>
        private void Apply(OrganizationContextResolution resolution)
        {
            this.Account = resolution.Account;
            this.Organization = resolution.Organization;
            this.Capabilities = resolution.Capabilities;
            this.IsInstallationAdministrator = resolution.IsInstallationAdministrator;
            this.Errors = resolution.Errors;
            this.IsLoading = resolution.IsLoading;
        }

        /// <summary>
        /// Starts the resolution of a location: a loading resolution, then the loaded one. A null location stays loading
        /// with nothing loaded.
        /// </summary>
        /// <param name="location">The location to resolve, or <see langword="null" /> to reset the context.</param>
        /// <returns>The resolutions of the location.</returns>
        private IObservable<OrganizationContextResolution> Resolve(OrganizationLocation location)
        {
            var loading = OrganizationContextResolution.CreateLoading(location);

            return location is null
                ? Observable.Return(loading)
                : Observable.FromAsync(cancellationToken => this.LoadAsync(location, cancellationToken)).StartWith(loading);
        }

        /// <summary>
        /// Loads the account, or the account with the organization and its capabilities in one request, that a location
        /// designates, together with the Installation Administrator role. A role that cannot be read refuses the installation
        /// administration pages only: the other pages stay usable, without the way into the installation administration.
        /// </summary>
        /// <param name="location">The location to load.</param>
        /// <param name="cancellationToken">The token that cancels the loading when another organization is designated.</param>
        /// <returns>The resolution of the location.</returns>
        private async Task<OrganizationContextResolution> LoadAsync(OrganizationLocation location, CancellationToken cancellationToken)
        {
            if (location.Kind == OrganizationLocationKind.None)
            {
                return OrganizationContextResolution.CreateNotFound(location);
            }

            try
            {
                var contextRead = this.ReadContextAsync(location, cancellationToken);
                var roleRead = this.ReadInstallationRoleAsync(cancellationToken);
                await Task.WhenAll(contextRead, roleRead);
                var context = await contextRead;
                var role = await roleRead;

                if (context.IsError)
                {
                    return OrganizationContextResolution.CreateRefused(location, context.Errors);
                }

                if (role.IsError && location.Kind == OrganizationLocationKind.Installation)
                {
                    return OrganizationContextResolution.CreateRefused(location, role.Errors);
                }

                var value = context.Value;

                return OrganizationContextResolution.CreateReady(location, value.Account, value.Organization, value.Capabilities, !role.IsError && role.Value);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                this.LogResolutionFailure(exception);

                var error = Error.Unexpected(ErrorCodes.Unavailable, "The organization context could not be resolved.");

                return OrganizationContextResolution.CreateRefused(location, [error]);
            }
        }

        /// <summary>
        /// Reads the account with the organization that a location designates, or the account alone when it designates none.
        /// </summary>
        /// <param name="location">The location to read.</param>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>The context, without organization and capabilities outside the organization pages, or the errors of the service.</returns>
        private async Task<ErrorOr<OrganizationContext>> ReadContextAsync(OrganizationLocation location, CancellationToken cancellationToken)
        {
            if (location.Kind == OrganizationLocationKind.Organization)
            {
                return await this.contextService.GetOrganizationContextAsync(location.Slug, cancellationToken);
            }

            var account = await this.contextService.GetAccountAsync(cancellationToken);

            return account.Then(value => new OrganizationContext(value, null, null));
        }

        /// <summary>
        /// Reads the Installation Administrator role of the current account. Every failure is logged and returned as an error, so
        /// that it never prevents a page that does not depend on the role.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the request.</param>
        /// <returns>Whether the account is an Installation Administrator, or the errors that prevented the read.</returns>
        private async Task<ErrorOr<bool>> ReadInstallationRoleAsync(CancellationToken cancellationToken)
        {
            try
            {
                var role = await this.contextService.GetIsInstallationAdministratorAsync(cancellationToken);

                if (role.IsError)
                {
                    this.LogRoleFailure(null, role.FirstError.Description);
                }

                return role;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                this.LogRoleFailure(exception, exception.Message);

                return Error.Unexpected(ErrorCodes.Unavailable, "The Installation Administrator role could not be read.");
            }
        }
    }
}
