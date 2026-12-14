// ------------------------------------------------------------------------------------------------
// <copyright file="ProjectModelService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.ModelLoading
{
    using System.Reactive.Subjects;

    using Microsoft.Extensions.Options;

    using Mycelium.Bloom.Core.Configuration;

    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Dal;

    using DtoElement = SysML2.NET.Core.DTO.Root.Elements.IElement;
    using DtoNamespace = SysML2.NET.Core.DTO.Root.Namespaces.INamespace;

    /// <summary>
    /// Holds the model of the configured server project in the assembler of the page, and follows its new commits.
    /// </summary>
    /// <remarks>
    /// One instance per page session. The model is updated in place: the assembler keeps the same objects for the elements
    /// that stay, so the views keep their references. A periodic check runs on the synchronization context that created the
    /// service (the renderer of the page), so the model never changes while the page renders it.
    /// </remarks>
    public sealed class ProjectModelService : IProjectModelService, IDisposable
    {
        /// <summary>
        /// The server project settings.
        /// </summary>
        private readonly ServerModelOptions options;

        /// <summary>
        /// The reader of the server project.
        /// </summary>
        private readonly IServerProjectReader reader;

        /// <summary>
        /// The SDK assembler that owns the canonical objects of the page.
        /// </summary>
        private readonly IAssembler assembler;

        /// <summary>
        /// The time provider of the periodic check.
        /// </summary>
        private readonly TimeProvider timeProvider;

        /// <summary>
        /// The logger of the failed checks.
        /// </summary>
        private readonly ILogger<ProjectModelService> logger;

        /// <summary>
        /// Keeps one reading of the server at a time.
        /// </summary>
        private readonly SemaphoreSlim gate = new(1, 1);

        /// <summary>
        /// Publishes the new model.
        /// </summary>
        private readonly Subject<INamespace> modelChanged = new();

        /// <summary>
        /// Stops the periodic checks when the page closes.
        /// </summary>
        private readonly CancellationTokenSource lifetime = new();

        /// <summary>
        /// The identifiers of the elements of the last read of the project.
        /// </summary>
        private HashSet<Guid> elementIds = [];

        /// <summary>
        /// The synchronization context on which the periodic checks run, or <see langword="null" /> to run them on the timer.
        /// </summary>
        private SynchronizationContext dispatcher;

        /// <summary>
        /// The root namespace of the project, once read.
        /// </summary>
        private INamespace root;

        /// <summary>
        /// The head commit of the last read of the project.
        /// </summary>
        private Guid head;

        /// <summary>
        /// The periodic check, started by the first read.
        /// </summary>
        private ITimer timer;

        /// <summary>
        /// Initializes a new instance of the <see cref="ProjectModelService" /> class.
        /// </summary>
        /// <param name="options">The server project settings.</param>
        /// <param name="reader">The reader of the server project.</param>
        /// <param name="assembler">The SDK assembler that owns the canonical objects of the page.</param>
        /// <param name="timeProvider">The time provider of the periodic check.</param>
        /// <param name="logger">The logger of the failed checks.</param>
        public ProjectModelService(IOptions<ServerModelOptions> options, IServerProjectReader reader, IAssembler assembler, TimeProvider timeProvider, ILogger<ProjectModelService> logger)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(reader);
            ArgumentNullException.ThrowIfNull(assembler);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(logger);

            this.options = options.Value;
            this.reader = reader;
            this.assembler = assembler;
            this.timeProvider = timeProvider;
            this.logger = logger;
            this.dispatcher = SynchronizationContext.Current;
        }

        /// <summary>
        /// Gets a value indicating whether a server project is configured; otherwise Bloom shows its sample model.
        /// </summary>
        public bool IsServerProject => this.options.IsConfigured;

        /// <summary>
        /// Gets the identifier of the server project, or <see cref="Guid.Empty" /> when none is configured.
        /// </summary>
        public Guid ProjectId => this.IsServerProject ? this.options.Project : Guid.Empty;

        /// <summary>
        /// Gets the notifications of a new model, published on the caller of <see cref="RefreshAsync" /> after the model has changed.
        /// </summary>
        public IObservable<INamespace> ModelChanged => this.modelChanged;

        /// <summary>
        /// Reads the project at the head of its default branch, on the first call, and starts following it.
        /// </summary>
        /// <param name="cancellationToken">Cancels the reading.</param>
        /// <returns>The root namespace of the project.</returns>
        /// <exception cref="InvalidOperationException">No server project is configured, or the project has no single root.</exception>
        public async Task<INamespace> LoadAsync(CancellationToken cancellationToken)
        {
            if (!this.IsServerProject)
            {
                throw new InvalidOperationException("No server project is configured.");
            }

            await this.gate.WaitAsync(cancellationToken);

            try
            {
                if (this.root is null)
                {
                    var headCommit = await this.reader.ReadHeadAsync(cancellationToken);
                    var elements = await this.reader.ReadElementsAsync(headCommit, cancellationToken);

                    this.root = this.Synchronize(elements);
                    this.head = headCommit;
                    this.timer = this.timeProvider.CreateTimer(_ => this.CheckOnDispatcher(), null, this.options.RefreshInterval, this.options.RefreshInterval);
                }

                return this.root;
            }
            finally
            {
                this.gate.Release();
            }
        }

        /// <summary>
        /// Reads the head commit again and, when it has moved, updates the model in place and publishes <see cref="ModelChanged" />.
        /// </summary>
        /// <param name="cancellationToken">Cancels the check.</param>
        /// <returns>
        /// <see langword="true" /> when the model has changed; <see langword="false" /> when it has not, when it is not loaded yet,
        /// or when the server could not be read (the failure is logged and the next check tries again).
        /// </returns>
        public async Task<bool> RefreshAsync(CancellationToken cancellationToken)
        {
            if (this.root is null)
            {
                return false;
            }

            this.dispatcher = SynchronizationContext.Current ?? this.dispatcher;

            try
            {
                if (!await this.ReadNewHeadAsync(cancellationToken))
                {
                    return false;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                this.logger.LogWarning(exception, "The project {ProjectId} could not be read again from {Server}", this.options.Project, this.options.Server);

                return false;
            }

            this.modelChanged.OnNext(this.root);

            return true;
        }

        /// <summary>
        /// Tells whether an element still belongs to the project.
        /// </summary>
        /// <param name="element">The element.</param>
        /// <returns><see langword="true" /> when the last read of the project contains the element.</returns>
        public bool Contains(IElement element)
        {
            return element is not null && this.elementIds.Contains(element.Id);
        }

        /// <summary>
        /// Stops the periodic checks.
        /// </summary>
        public void Dispose()
        {
            if (this.lifetime.IsCancellationRequested)
            {
                return;
            }

            this.lifetime.Cancel();
            this.timer?.Dispose();
            this.modelChanged.OnCompleted();
            this.modelChanged.Dispose();
            this.lifetime.Dispose();
        }

        /// <summary>
        /// Reads the project again when its head has moved, and updates the model.
        /// </summary>
        /// <param name="cancellationToken">Cancels the reading.</param>
        /// <returns><see langword="true" /> when the model has changed.</returns>
        private async Task<bool> ReadNewHeadAsync(CancellationToken cancellationToken)
        {
            await this.gate.WaitAsync(cancellationToken);

            try
            {
                var headCommit = await this.reader.ReadHeadAsync(cancellationToken);

                if (headCommit == this.head)
                {
                    return false;
                }

                var elements = await this.reader.ReadElementsAsync(headCommit, cancellationToken);
                this.Synchronize(elements);
                this.head = headCommit;

                return true;
            }
            finally
            {
                this.gate.Release();
            }
        }

        /// <summary>
        /// Puts the elements of a read of the project in the assembler, and removes the elements that are gone.
        /// </summary>
        /// <param name="elements">The element DTOs of the project.</param>
        /// <returns>The root namespace of the project.</returns>
        /// <exception cref="InvalidOperationException">The project has no single root namespace.</exception>
        private INamespace Synchronize(IReadOnlyList<DtoElement> elements)
        {
            var rootIds = elements.OfType<DtoNamespace>().Where(element => !element.OwningRelationship.HasValue).Select(element => element.Id).ToList();

            if (rootIds.Count != 1)
            {
                throw new InvalidOperationException($"The project {this.options.Project} must have exactly one root namespace, not {rootIds.Count}.");
            }

            this.assembler.Synchronize(elements);

            var newIds = elements.Select(element => element.Id).ToHashSet();

            // The assembler updates the objects that stay but keeps the ones that are gone.
            foreach (var removedId in this.elementIds.Where(id => !newIds.Contains(id)))
            {
                this.assembler.Cache.TryRemove(removedId, out _);
            }

            this.elementIds = newIds;

            return this.assembler.Cache.TryGetValue(rootIds[0], out var rootElement) && rootElement.Value is INamespace rootNamespace
                ? rootNamespace
                : throw new InvalidOperationException("The SDK assembler did not produce the root namespace of the project.");
        }

        /// <summary>
        /// Runs a periodic check on the renderer of the page, so that the model does not change while the page renders it.
        /// </summary>
        private void CheckOnDispatcher()
        {
            if (this.lifetime.IsCancellationRequested)
            {
                return;
            }

            if (this.dispatcher is null)
            {
                _ = this.CheckAsync();
            }
            else
            {
                this.dispatcher.Post(_ => _ = this.CheckAsync(), null);
            }
        }

        /// <summary>
        /// Runs one periodic check, which stops quietly when the page closes.
        /// </summary>
        /// <returns>The check.</returns>
        private async Task CheckAsync()
        {
            try
            {
                await this.RefreshAsync(this.lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                // The page has closed.
            }
            catch (ObjectDisposedException)
            {
                // The page has closed during the check.
            }
        }
    }
}
