// ------------------------------------------------------------------------------------------------
// <copyright file="DropZoneBase.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.Components.UI.Common.DragAndDrop
{
    using System.Reactive;
    using System.Reactive.Disposables;
    using System.Reactive.Linq;

    using DynamicData.Binding;

    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.DragAndDrop;

    using ReactiveUI;

    /// <summary>Derives native drop acceptance from circuit data and the current typed target.</summary>
    /// <typeparam name="TPayload">The supported application payload.</typeparam>
    /// <typeparam name="TLocation">The target's coordinate or insertion-location type.</typeparam>
    public abstract class DropZoneBase<TPayload, TLocation> : BloomReactiveInjectableComponentBase<IDragSession> where TPayload : DragPayload
    {
        /// <summary>Owns the current source/target observations without owning those services.</summary>
        private readonly CompositeDisposable observations = new();

        /// <summary>The target currently observed by this mount.</summary>
        private IDropTarget<TPayload, TLocation> observedTarget;

        /// <summary>The circuit session currently observed by this mount.</summary>
        private IDragSession observedSession;

        /// <summary>Rejects events once this drop zone is unmounted.</summary>
        private bool disposed;

        /// <summary>Gets or sets the required application target, which publishes capability changes.</summary>
        [Parameter, EditorRequired]
        public IDropTarget<TPayload, TLocation> Target { get; set; }

        /// <summary>Gets or sets optional presentation feedback invoked only after the target accepts placement.</summary>
        [Parameter]
        public EventCallback DropAccepted { get; set; }

        /// <summary>Gets current derived acceptance; no independent browser permission state is stored.</summary>
        public bool AcceptsCurrent => !this.disposed && this.ViewModel.Current is TPayload payload && this.CanAccept(payload);

        /// <summary>Resolves a native drop and revalidates its payload and target after asynchronous work.</summary>
        /// <param name="args">The drop event retaining the actual release coordinates.</param>
        /// <returns>Completion of target acceptance and operation-specific session cleanup.</returns>
        public async Task DropAsync(DragEventArgs args)
        {
            var session = this.ViewModel;

            if (this.disposed || session.Current is not TPayload payload)
            {
                return;
            }

            var target = this.Target;

            try
            {
                if (!this.CanAccept(payload))
                {
                    return;
                }

                var location = await this.ResolveLocation(args);

                if (!this.disposed && ReferenceEquals(session, this.ViewModel) && ReferenceEquals(target, this.Target)
                    && ReferenceEquals(payload, session.Current) && this.CanAccept(payload) && target.Accept(payload, location))
                {
                    await this.DropAccepted.InvokeAsync();
                }
            }
            finally
            {
                session.End(payload);
            }
        }

        /// <summary>Rebinds the existing reactive lifecycle when the target or circuit reference changes.</summary>
        protected override void OnParametersSet()
        {
            base.OnParametersSet();
            ArgumentNullException.ThrowIfNull(this.Target);

            if (ReferenceEquals(this.observedTarget, this.Target) && ReferenceEquals(this.observedSession, this.ViewModel))
            {
                return;
            }

            this.observations.Clear();
            this.observedTarget = this.Target;
            this.observedSession = this.ViewModel;
            this.observations.Add(this.ViewModel.WhenAnyPropertyChanged().Select(_ => Unit.Default)
                .Merge(this.Target.WhenAnyPropertyChanged().Select(_ => Unit.Default))
                .StartWith(Unit.Default).Select(_ => this.AcceptsCurrent).DistinctUntilChanged()
                .Subscribe(_ => this.InvokeAsync(this.StateHasChanged)));
        }

        /// <summary>Checks application target policy and any native mount-ownership restriction.</summary>
        /// <param name="payload">The current typed payload.</param>
        /// <returns>Whether this mounted target can process the drop now.</returns>
        protected virtual bool CanAccept(TPayload payload) => this.Target.CanAccept(payload);

        /// <summary>Resolves target-specific location from the native release event.</summary>
        /// <param name="args">The event containing unrounded client coordinates.</param>
        /// <returns>The location in the target's existing coordinate model.</returns>
        protected abstract ValueTask<TLocation> ResolveLocation(DragEventArgs args);

        /// <summary>Detaches replaced-target observations and ends this mount's reactive lifetime.</summary>
        /// <param name="disposing">Whether managed subscriptions are being released.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.disposed = true;
                this.observations.Dispose();
                this.observedTarget = null;
                this.observedSession = null;
            }

            base.Dispose(disposing);
        }
    }
}
