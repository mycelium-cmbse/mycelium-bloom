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

    /// <summary>Owns derived presentation and operation revalidation for one mounted typed target.</summary>
    /// <typeparam name="TPayload">The supported application payload.</typeparam>
    public abstract class DropZoneViewModel<TPayload> : DisposableViewModel where TPayload : DragPayload
    {
        /// <summary>The borrowed circuit session, never forwarded as rendering state.</summary>
        private readonly IDragSession session;

        /// <summary>Owns native availability supplied by this mount.</summary>
        private readonly BehaviorSubject<bool> nativeAvailability = new(false);

        /// <summary>Publishes meaningful acceptance changes.</summary>
        private ObservableAsPropertyHelper<bool> acceptsCurrent;

        /// <summary>Publishes meaningful rejection-feedback changes.</summary>
        private ObservableAsPropertyHelper<string> currentDropHint;

        /// <summary>Publishes meaningful preview-presentation changes.</summary>
        private ObservableAsPropertyHelper<string> previewStyle;

        /// <summary>Rejects late work after the mount or target is replaced.</summary>
        private bool disposed;

        /// <summary>Gets the target borrowed for this mounted lifetime.</summary>
        public IDropTarget<TPayload> Target { get; }

        /// <summary>Gets whether the current typed operation can be accepted by this mount.</summary>
        public bool AcceptsCurrent => !this.disposed && this.acceptsCurrent.Value;

        /// <summary>Gets target-specific feedback for a rejected internal drag.</summary>
        public string CurrentDropHint => this.disposed ? null : this.currentDropHint.Value;

        /// <summary>Gets target-specific preview styling only when appropriate for the current drag.</summary>
        public string PreviewStyle => this.disposed ? null : this.previewStyle.Value;

        /// <summary>Gets the actual typed operation without publishing raw session changes to rendering.</summary>
        internal TPayload CurrentPayload => this.disposed ? null : this.session.Current as TPayload;

        /// <summary>Creates mount-owned derived state over required caller-owned services.</summary>
        /// <param name="session">The circuit-owned canonical payload session.</param>
        /// <param name="target">The authoritative application target for this lifetime.</param>
        protected DropZoneViewModel(IDragSession session, IDropTarget<TPayload> target)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(target);
            this.session = session;
            this.Target = target;
        }

        /// <summary>Updates native availability without making it an independent application permission.</summary>
        /// <param name="available">Whether this mount's native resources and gesture ownership permit a drop.</param>
        public void SetNativeAvailability(bool available)
        {
            if (!this.disposed && this.nativeAvailability.Value != available)
            {
                this.nativeAvailability.OnNext(available);
            }
        }

        /// <summary>Checks live session identity, mount ownership and application policy.</summary>
        /// <param name="payload">The exact operation captured by the native event.</param>
        /// <returns>Whether that operation can still be accepted.</returns>
        internal bool CanAccept(TPayload payload) => !this.disposed && payload is not null && this.nativeAvailability.Value
            && ReferenceEquals(payload, this.session.Current) && this.Target.CanAccept(payload);

        /// <summary>Completes only the captured operation, including after this mount is disposed.</summary>
        /// <param name="payload">The operation whose native processing ended.</param>
        internal void End(TPayload payload) => this.session.End(payload);

        /// <summary>Initializes shared derived publication after the specialized constructor has established its inputs.</summary>
        protected void Initialize()
        {
            var changes = this.session.WhenAnyValue(value => value.Current).Select(_ => Unit.Default)
                .Merge(this.Target.WhenAnyPropertyChanged().Select(_ => Unit.Default))
                .Merge(this.nativeAvailability.Select(_ => Unit.Default)).Synchronize()
                .Select(_ => this.CurrentPayload is { } payload ? this.CreatePresentation(this.CanAccept(payload)) : default)
                .DistinctUntilChanged();
            var presentations = Observable.Create<Presentation>(observer => changes.Subscribe(presentation =>
            {
                using (this.DelayChangeNotifications())
                {
                    observer.OnNext(presentation);
                }
            }, observer.OnError, observer.OnCompleted)).Publish();
            this.acceptsCurrent = presentations.Select(value => value.AcceptsCurrent)
                .ToProperty(this, value => value.AcceptsCurrent, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.acceptsCurrent);
            this.currentDropHint = presentations.Select(value => value.Hint)
                .ToProperty(this, value => value.CurrentDropHint, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.currentDropHint);
            this.previewStyle = presentations.Select(value => value.PreviewStyle)
                .ToProperty(this, value => value.PreviewStyle, scheduler: ImmediateSequencer.Instance);
            this.Disposables.Add(this.previewStyle);
            this.Disposables.Add(presentations.Connect());
            this.Disposables.Add(this.nativeAvailability);
        }

        /// <summary>Projects target-specific presentation from the authoritative current acceptance decision.</summary>
        /// <param name="accepted">Whether live application and native ownership checks permit placement.</param>
        /// <returns>The coherent presentation for this target.</returns>
        protected abstract Presentation CreatePresentation(bool accepted);

        /// <summary>Releases only resources owned by this mounted presentation.</summary>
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

        /// <summary>Publishes acceptance, feedback and preview as one derived snapshot.</summary>
        /// <param name="AcceptsCurrent">Whether the current operation is accepted.</param>
        /// <param name="Hint">The optional rejection hint.</param>
        /// <param name="PreviewStyle">The optional target-specific preview styling.</param>
        protected readonly record struct Presentation(bool AcceptsCurrent, string Hint, string PreviewStyle);
    }
}
