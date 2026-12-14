// ------------------------------------------------------------------------------------------------
// <copyright file="ContextAwareService.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Core.Context
{
    using System.ComponentModel;
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using Mycelium.Bloom.Core.ModelLoading;
    using Mycelium.SDK;

    using ReactiveUI;

    using SysML2.NET.Core.POCO.Root.Elements;

    /// <summary>
    /// Provides reactive, circuit-scoped application context state.
    /// </summary>
    public sealed class ContextAwareService : ReactiveObject, IContextAwareService, IDisposable
    {
        /// <summary>Owns inspection clearing for this circuit's selection changes.</summary>
        private readonly IDisposable selectionChanges;

        /// <summary>Owns the dropping of the elements that the server project no longer has.</summary>
        private readonly IDisposable modelChanges;

        /// <summary>Gets or sets the canonical main selection using reference identity.</summary>
        public IElement SelectedElement
        {
            get;
            set
            {
                if (ReferenceEquals(field, value))
                {
                    return;
                }

                this.RaisePropertyChanging(nameof(this.SelectedElement));
                field = value;
                this.RaisePropertyChanged(nameof(this.SelectedElement));
            }
        }

        /// <summary>Gets or sets the canonical reference inspected independently of main selection.</summary>
        public IElement InspectedElement
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Gets or sets the validated project lifecycle state for this circuit.</summary>
        public ProjectLifecycleKind LifecycleState
        {
            get;
            set
            {
                if (!Enum.IsDefined(value))
                {
                    throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(ProjectLifecycleKind));
                }

                this.RaiseAndSetIfChanged(ref field, value);
            }
        } = ProjectLifecycleKind.Preparation;

        /// <summary>Observes canonical selection changes for the lifetime of this context.</summary>
        public ContextAwareService()
            : this(null)
        {
        }

        /// <summary>Observes canonical selection changes, and the changes of the server project, for the lifetime of this context.</summary>
        /// <param name="projectModel">The model of the server project, or <see langword="null" /> when Bloom shows its sample model.</param>
        public ContextAwareService(IProjectModelService projectModel)
        {
            this.selectionChanges = this.Changing
                .Where(change => change.PropertyName == nameof(this.SelectedElement))
                .Subscribe(_ => this.InspectedElement = null);

            this.modelChanges = projectModel is { IsServerProject: true }
                ? projectModel.ModelChanged.Subscribe(_ => this.DropRemovedElements(projectModel))
                : Disposable.Empty;
        }

        /// <summary>Detaches inspection clearing when the owning circuit ends.</summary>
        public void Dispose()
        {
            this.selectionChanges.Dispose();
            this.modelChanges.Dispose();
        }

        /// <summary>
        /// Clears the selected or inspected element when another commit removed it from the server project,
        /// so that no panel keeps showing it, even a panel that was closed during the change.
        /// </summary>
        /// <param name="projectModel">The model of the server project.</param>
        private void DropRemovedElements(IProjectModelService projectModel)
        {
            if (this.InspectedElement is { } inspected && !projectModel.Contains(inspected))
            {
                this.InspectedElement = null;
            }

            if (this.SelectedElement is { } selected && !projectModel.Contains(selected))
            {
                this.SelectedElement = null;
            }
        }
    }
}
