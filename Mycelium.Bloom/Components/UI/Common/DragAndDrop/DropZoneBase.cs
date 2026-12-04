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
    using Microsoft.AspNetCore.Components;
    using Microsoft.AspNetCore.Components.Web;

    using Mycelium.Bloom.Core.DragAndDrop;
    using Mycelium.Bloom.Model.DragAndDrop;
    using Mycelium.Bloom.ViewModel.DragAndDrop;

    /// <summary>Binds native drop events to one mount-owned reactive target presentation.</summary>
    /// <typeparam name="TPayload">The supported application payload.</typeparam>
    /// <typeparam name="TLocation">The target's coordinate or insertion-location type.</typeparam>
    public abstract class DropZoneBase<TPayload, TLocation> : BloomReactiveComponentBase<DropZoneViewModel<TPayload>>
        where TPayload : DragPayload
    {
        /// <summary>Rejects native callbacks after this component is unmounted.</summary>
        private bool disposed;

        /// <summary>Gets the target supplied by the specialized component.</summary>
        protected abstract IDropTarget<TPayload, TLocation> DropTarget { get; }

        /// <summary>Gets whether native resources and gesture ownership permit processing at this mount.</summary>
        protected virtual bool IsNativeAvailable => true;

        /// <summary>Gets current acceptance from the mount's derived presentation.</summary>
        public bool AcceptsCurrent => this.ViewModel.AcceptsCurrent;

        /// <summary>Gets the optional target-owned rejection feedback.</summary>
        public string CurrentDropHint => this.ViewModel.CurrentDropHint;

        /// <summary>Gets the target's derived preview styling.</summary>
        public string PreviewStyle => this.ViewModel.PreviewStyle;

        /// <summary>Keeps presentation creation and disposal owned by this mount's registered factory.</summary>
        /// <param name="parameters">The native target and presentation callback parameters.</param>
        /// <returns>Completion of normal parameter binding.</returns>
        /// <exception cref="InvalidOperationException">Thrown when a caller supplies this mount's owned ViewModel.</exception>
        public override Task SetParametersAsync(ParameterView parameters)
        {
            if (parameters.TryGetValue<object>(nameof(this.ViewModel), out _))
            {
                throw new InvalidOperationException("A drop zone owns its ViewModel; supply its target instead.");
            }

            return base.SetParametersAsync(parameters);
        }

        /// <summary>Resolves native coordinates and delegates revalidation to the captured mount owner.</summary>
        /// <param name="args">The native release event.</param>
        /// <returns>Completion of acceptance, feedback and operation-specific cleanup.</returns>
        public async Task DropAsync(DragEventArgs args)
        {
            if (this.disposed)
            {
                return;
            }

            var viewModel = this.ViewModel;
            viewModel.SetNativeAvailability(this.IsNativeAvailable);
            var payload = viewModel.CurrentPayload;

            if (payload is null)
            {
                return;
            }

            try
            {
                if (!viewModel.CanAccept(payload))
                {
                    return;
                }

                var location = await this.ResolveLocation(args);

                if (!this.IsCurrentMount(viewModel))
                {
                    return;
                }

                viewModel.SetNativeAvailability(this.IsNativeAvailable);
                if (!viewModel.CanAccept(payload))
                {
                    return;
                }

                var result = this.DropTarget.Accept(payload, location);

                if (result is { IsAccepted: true } && this.IsCurrentMount(viewModel))
                {
                    await this.NotifyAcceptedAsync(result);
                }
            }
            finally
            {
                viewModel.End(payload);
            }
        }

        /// <summary>Checks whether the captured operation still belongs to this live mount and target.</summary>
        /// <param name="viewModel">The mount owner captured before native location resolution.</param>
        /// <returns>Whether the current component and target still own that operation.</returns>
        private bool IsCurrentMount(DropZoneViewModel<TPayload> viewModel) => !this.disposed
            && ReferenceEquals(viewModel, this.ViewModel) && ReferenceEquals(viewModel.Target, this.DropTarget);

        /// <summary>Creates independent derived state through the specialized component's required factory.</summary>
        /// <returns>The ViewModel owned by this mount and target lifetime.</returns>
        protected abstract DropZoneViewModel<TPayload> CreateViewModel();

        /// <summary>Forwards the actual successful operation result to target-specific presentation.</summary>
        /// <param name="result">The accepted result returned by this operation's target.</param>
        /// <returns>Completion of the specialized presentation callback.</returns>
        protected abstract Task NotifyAcceptedAsync(DropResult result);

        /// <summary>Replaces owned state when the authoritative target is replaced.</summary>
        protected override void OnParametersSet()
        {
            ArgumentNullException.ThrowIfNull(this.DropTarget);
            var nativeAvailable = this.IsNativeAvailable;

            if (!ReferenceEquals(this.ViewModel?.Target, this.DropTarget))
            {
                var replacement = this.CreateViewModel();
                replacement.SetNativeAvailability(nativeAvailable);
                var previous = this.ViewModel;
                this.ViewModel = replacement;
                previous?.Dispose();
            }
            else
            {
                this.ViewModel.SetNativeAvailability(nativeAvailable);
            }

            base.OnParametersSet();
        }

        /// <summary>Resolves the existing target-specific native location.</summary>
        /// <param name="args">The event containing unrounded client coordinates.</param>
        /// <returns>The location in the target's coordinate model.</returns>
        protected abstract ValueTask<TLocation> ResolveLocation(DragEventArgs args);

        /// <summary>Disposes mount-owned derived state and the framework's single rendering observation.</summary>
        /// <param name="disposing">Whether managed resources are being released.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.disposed = true;
            }

            base.Dispose(disposing);

            if (disposing)
            {
                this.ViewModel?.Dispose();
            }
        }
    }
}
