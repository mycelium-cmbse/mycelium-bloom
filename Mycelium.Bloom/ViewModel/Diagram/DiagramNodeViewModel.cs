// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramNodeViewModel.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using System.Collections.Immutable;

    using Mycelium.Bloom.Model.Diagram;

    using ReactiveUI;

    /// <summary>Retains observable notation, selection and boundary presentations for one tab-owned occurrence.</summary>
    public sealed class DiagramNodeViewModel : DiagramElementViewModel
    {
        /// <summary>The current immutable notation snapshot.</summary>
        private DiagramNodePresentation presentation;

        /// <summary>The occurrence-local position retained across renderer mounts.</summary>
        private DiagramPoint position;

        /// <summary>The boundary presentations scoped to this occurrence.</summary>
        private ImmutableArray<DiagramBoundaryViewModel> boundaryFeatures = [];

        /// <summary>The latest resize permission supplied by the tab owner.</summary>
        private bool resizePermitted;

        /// <summary>Gets whether the retained tool and editing policy permit resizing this occurrence.</summary>
        public bool CanResize
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Gets the current graphical position independently of canonical model data.</summary>
        public DiagramPoint Position
        {
            get => this.position;
            private set => this.RaiseAndSetIfChanged(ref this.position, value);
        }

        /// <summary>Gets the current graphical dimensions independently of canonical model data.</summary>
        public DiagramSize Size
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Gets the current notation, including geometry, without changing canonical objects.</summary>
        public DiagramNodePresentation Presentation
        {
            get => this.presentation;
            private set => this.RaiseAndSetIfChanged(ref this.presentation, value);
        }

        /// <summary>Gets the observable boundary occurrences; none subscribes to shared selection itself.</summary>
        public ImmutableArray<DiagramBoundaryViewModel> BoundaryFeatures
        {
            get => this.boundaryFeatures;
            private set => this.RaiseAndSetIfChanged(ref this.boundaryFeatures, value);
        }

        /// <summary>Gets the authoritative compartment contents, including all plain and selectable rows.</summary>
        public ImmutableArray<DiagramCompartmentViewModel> Compartments
        {
            get;
            private set => this.RaiseAndSetIfChanged(ref field, value);
        } = [];

        /// <summary>Creates presentation state for one graphical node occurrence.</summary>
        /// <param name="presentation">The immutable canonical projection.</param>
        /// <param name="owner">The tab-owned state authority.</param>
        internal DiagramNodeViewModel(DiagramNodePresentation presentation, IDiagramViewModel owner)
            : base(presentation.Occurrence.Element, owner)
        {
            this.Update(presentation);
            this.Position = new DiagramPoint(presentation.Occurrence.X, presentation.Occurrence.Y);
            this.Size = new DiagramSize(presentation.Occurrence.Width, presentation.Occurrence.Height);
        }

        /// <summary>Applies graphical coordinates validated by the tab owner.</summary>
        /// <param name="value">The accepted finite model-space position.</param>
        internal void SetPosition(DiagramPoint value) => this.Position = value;

        /// <summary>Applies graphical dimensions validated by the tab owner.</summary>
        /// <param name="value">The accepted model-space dimensions.</param>
        internal void SetSize(DiagramSize value) => this.Size = value;

        /// <summary>Applies relative dimensions through the tab's geometry and permission authority.</summary>
        /// <param name="dx">The horizontal model-space size change.</param>
        /// <param name="dy">The vertical model-space size change.</param>
        /// <returns>Whether this occurrence accepted resizing.</returns>
        public bool ResizeBy(double dx, double dy) => this.CanResize
            && this.Owner.ResizeNode(this.Presentation.Occurrence.Id, this.Size.Width + dx, this.Size.Height + dy);

        /// <summary>Applies the owner's permission while preserving this occurrence's resize restriction.</summary>
        /// <param name="permitted">Whether the tab's retained tool and editing policy allow resizing.</param>
        internal void SetResizePermitted(bool permitted)
        {
            this.resizePermitted = permitted;
            this.CanResize = permitted && this.Presentation.Occurrence.IsResizable;
        }

        /// <summary>Gets nested state retained by this exact parent occurrence.</summary>
        /// <param name="projection">The child view's immutable notation.</param>
        /// <returns>The tab-owned child state.</returns>
        public IDiagramViewModel GetNestedView(DiagramProjection projection) => this.Owner.GetNestedView(this.Presentation.Occurrence.Id, projection);

        /// <summary>Replaces only presentation data, retaining boundary state where the occurrence association is unchanged.</summary>
        /// <param name="value">The validated notation for this same occurrence and canonical object.</param>
        internal void Update(DiagramNodePresentation value)
        {
            if (ReferenceEquals(this.Presentation, value))
            {
                return;
            }

            var features = value is DiagramShellPresentation shell ? shell.Boundary : [];
            var boundaries = ImmutableArray.CreateBuilder<DiagramBoundaryViewModel>(features.Length);

            for (var index = 0; index < features.Length; index++)
            {
                var boundary = features[index];
                var state = index < this.boundaryFeatures.Length && ReferenceEquals(this.boundaryFeatures[index].Element, boundary.Element)
                    ? this.boundaryFeatures[index]
                    : new DiagramBoundaryViewModel(boundary, this.Owner);
                state.Update(boundary);
                boundaries.Add(state);
            }

            var updated = boundaries.MoveToImmutable();

            if (!this.boundaryFeatures.SequenceEqual(updated))
            {
                this.BoundaryFeatures = updated;
            }

            this.UpdateCompartments(value is DiagramShellPresentation content ? content.Compartments : []);

            if (this.Presentation is { } previous && !(previous.Occurrence.X, previous.Occurrence.Y).Equals((value.Occurrence.X, value.Occurrence.Y)))
            {
                this.Position = new DiagramPoint(value.Occurrence.X, value.Occurrence.Y);
            }

            if (this.Presentation is { } prior && !(prior.Occurrence.Width, prior.Occurrence.Height).Equals((value.Occurrence.Width, value.Occurrence.Height)))
            {
                this.Size = new DiagramSize(value.Occurrence.Width, value.Occurrence.Height);
            }

            this.Presentation = value;
            this.SetResizePermitted(this.resizePermitted);
        }

        /// <summary>Reconciles canonical row state across reordering before publishing coherent compartment contents.</summary>
        /// <param name="compartments">The current immutable compartment presentations.</param>
        private void UpdateCompartments(ImmutableArray<DiagramCompartmentPresentation> compartments)
        {
            var previous = this.Compartments.SelectMany(compartment => compartment.Rows).Select(row => row.Selection).OfType<DiagramCompartmentRowViewModel>().ToList();
            var states = ImmutableArray.CreateBuilder<DiagramCompartmentViewModel>(compartments.Length);

            foreach (var compartment in compartments)
            {
                var rows = ImmutableArray.CreateBuilder<DiagramCompartmentViewModel.Row>(compartment.Rows.Length);

                foreach (var row in compartment.Rows)
                {
                    DiagramCompartmentRowViewModel state = null;

                    if (row.Element is not null)
                    {
                        state = previous.FirstOrDefault(candidate => ReferenceEquals(candidate.Element, row.Element))
                            ?? new DiagramCompartmentRowViewModel(row, this.Owner);
                        previous.Remove(state);
                    }

                    rows.Add(new DiagramCompartmentViewModel.Row(row, state));
                }

                states.Add(new DiagramCompartmentViewModel(compartment.Title, rows.MoveToImmutable(), compartment.IsTruncated, compartment.GraphicalView));
            }

            this.Compartments = states.MoveToImmutable();

            foreach (var retired in previous)
            {
                retired.SetSelected(false);
            }
        }
    }
}
