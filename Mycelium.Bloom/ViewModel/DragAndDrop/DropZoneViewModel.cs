// ------------------------------------------------------------------------------------------------
// <copyright file="DropZoneViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.DragAndDrop
{
    using System.Reactive;
    using System.Reactive.Linq;
    using System.Reactive.Subjects;

    using DynamicData.Binding;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.DragAndDrop;

    using ReactiveUI;
    using ReactiveUI.Primitives.Concurrency;

    /// <summary>Owns reactive acceptance and typed execution for one mounted application target.</summary>
    /// <typeparam name="TPayload">The supported payload.</typeparam>
    /// <typeparam name="TLocation">The native target location.</typeparam>
    /// <typeparam name="TResult">The exact application result.</typeparam>
    /// <typeparam name="TTarget">The borrowed target's presentation and operation contract.</typeparam>
    public class DropZoneViewModel<TPayload, TLocation, TResult, TTarget> : DisposableViewModel
        where TPayload : DragPayload where TResult : DropResult where TTarget : class, IDropTarget<TPayload, TLocation, TResult>
    {
        /// <summary>The borrowed circuit session.</summary>
        private readonly IDragSession session;

        /// <summary>Owns this mount's native availability.</summary>
        private readonly BehaviorSubject<bool> nativeAvailability = new(false);

        /// <summary>Publishes meaningful acceptance changes.</summary>
        private readonly ObservableAsPropertyHelper<bool> acceptsCurrent;

        /// <summary>Rejects late operations after disposal.</summary>
        private bool disposed;

        /// <summary>Gets the single authoritative target borrowed by this mount.</summary>
        public TTarget Target { get; }

        /// <summary>Gets whether the current operation is accepted.</summary>
        public bool AcceptsCurrent => !this.disposed && this.acceptsCurrent.Value;

        /// <summary>Gets the captured payload without publishing raw session values to rendering.</summary>
        internal TPayload CurrentPayload => this.disposed ? null : this.session.Current as TPayload;

        /// <summary>Gets shared notifications used to derive specialized presentation coherently.</summary>
        protected IObservable<Unit> PresentationChanges { get; }

        /// <summary>Creates fully initialized acceptance and observation ownership.</summary>
        /// <param name="session">The required circuit-owned session.</param>
        /// <param name="target">The required borrowed typed target.</param>
        public DropZoneViewModel(IDragSession session, TTarget target)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(target);
            this.session = session;
            this.Target = target;
            var changes = this.session.WhenAnyValue(value => value.Current).Select(_ => Unit.Default)
                .Merge(this.Target.WhenAnyPropertyChanged().Select(_ => Unit.Default))
                .Merge(this.nativeAvailability.Select(_ => Unit.Default)).Synchronize();
            var publication = Observable.Create<Unit>(observer => changes.Subscribe(change =>
            {
                using (this.DelayChangeNotifications())
                {
                    observer.OnNext(change);
                }
            }, observer.OnError, observer.OnCompleted)).Replay(1);
            this.PresentationChanges = publication;
            this.acceptsCurrent = publication.Select(_ => this.CanAccept(this.CurrentPayload))
                .ToProperty(this, value => value.AcceptsCurrent, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.acceptsCurrent);
            this.Disposables.Add(publication.Connect());
            this.Disposables.Add(this.nativeAvailability);
        }

        /// <summary>Forwards native readiness without deriving application policy.</summary>
        /// <param name="available">Whether this mount's renderer and gesture ownership permit native processing.</param>
        public void SetNativeAvailability(bool available)
        {
            if (!this.disposed && this.nativeAvailability.Value != available)
            {
                this.nativeAvailability.OnNext(available);
            }
        }

        /// <summary>Revalidates and performs an operation, completing only its captured session in all cases.</summary>
        /// <param name="payload">The exact payload captured before native coordinate resolution.</param>
        /// <param name="location">The resolved target-specific location.</param>
        /// <returns>The typed target result, or null when no operation can be executed.</returns>
        public TResult Drop(TPayload payload, TLocation location)
        {
            try
            {
                return this.CanAccept(payload) ? this.Target.Accept(payload, location) : null;
            }
            finally
            {
                this.Cancel(payload);
            }
        }

        /// <summary>Completes a captured operation that cannot reach drop execution.</summary>
        /// <param name="payload">The exact operation cancelled at the native boundary.</param>
        internal void Cancel(TPayload payload) => this.session.End(payload);

        /// <summary>Checks current payload, native ownership, lifetime and application policy.</summary>
        /// <param name="payload">The captured typed operation.</param>
        /// <returns>Whether this mount can execute it now.</returns>
        private bool CanAccept(TPayload payload) => !this.disposed && payload is not null && this.nativeAvailability.Value
            && ReferenceEquals(payload, this.session.Current) && this.Target.CanAccept(payload);

        /// <summary>Releases only this mount's owned observations.</summary>
        /// <param name="disposing">Whether managed observations are being released.</param>
        protected override void Dispose(bool disposing)
        {
            if (!disposing || this.disposed)
            {
                return;
            }

            this.disposed = true;
            this.nativeAvailability.OnNext(false);
            base.Dispose(disposing);
        }
    }
}
