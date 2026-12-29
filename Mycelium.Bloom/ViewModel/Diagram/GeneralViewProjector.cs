// ------------------------------------------------------------------------------------------------
// <copyright file="GeneralViewProjector.cs" company="Starion Group S.A.">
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
    using Mycelium.Bloom.Model.Enum;

    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;

    /// <summary>Projects a General View's explicit canonical slice using shared notation and layout policies.</summary>
    public class GeneralViewProjector : DiagramProjector, IGeneralViewProjector
    {
        /// <summary>The initial overview budget; users may place additional existing elements normally.</summary>
        private const int OverviewNodeLimit = 12;

        /// <summary>Creates a General View projector over the registered notation and layout strategies.</summary>
        /// <param name="factories">The registered node policies.</param>
        /// <param name="edgeFactories">The optional registered relationship policies.</param>
        /// <param name="layout">The optional bound and initial-placement strategy.</param>
        public GeneralViewProjector(IEnumerable<IDiagramNodeFactory> factories, IEnumerable<IDiagramEdgeFactory> edgeFactories = null, IDiagramLayout layout = null)
            : base(factories, edgeFactories, layout)
        {
        }

        /// <summary>Projects the canonical model's owned subtree and its explicit member references within the configured limit.</summary>
        /// <param name="root">The loaded model root, or null when the workspace has no available model.</param>
        /// <returns>The bounded read-only slice; unavailable roots yield an empty view.</returns>
        public virtual DiagramProjection CreateForRoot(IElement root)
        {
            return this.CreateForRoots(root is null ? [] : [root]);
        }

        /// <summary>Projects the ownership forest without a synthetic semantic parent.</summary>
        /// <param name="roots">The canonical workspace roots.</param>
        /// <returns>The bounded diagram projection.</returns>
        private DiagramProjection CreateForRoots(IReadOnlyList<IElement> roots)
        {
            var owned = OwnedElements(roots);
            var elements = owned.SelectMany(element => element.OwnedRelationship.OfType<IMembership>()
                .Select(member => member.MemberElement).Where(member => member is not null).Prepend(element));

            return this.CreateCore(elements, null, false, roots.Count == 1 ? roots[0] : null);
        }

        /// <summary>Creates a compact loaded-model overview, prioritizing the root, packages and definitions.</summary>
        /// <param name="roots">The canonical workspace roots.</param>
        /// <returns>A bounded initial overview containing only relationships between its represented occurrences.</returns>
        public virtual DiagramProjection CreateOverviewForRoots(IReadOnlyList<IElement> roots)
        {
            var full = this.CreateForRoots(roots);
            var nodes = full.Nodes.OrderByDescending(node => node switch
                {
                    _ when roots.Contains(node.Occurrence.Element, ReferenceEqualityComparer.Instance) => 2,
                    DiagramPackagePresentation or DiagramShellPresentation { Kind: DiagramNodeKind.Definition } => 1,
                    _ => 0
                })
                .Take(OverviewNodeLimit).ToImmutableArray();
            var occurrences = nodes.Select(node => node.Occurrence.Id).ToHashSet();
            var edges = full.Edges.Where(edge => occurrences.Contains(edge.Source) && occurrences.Contains(edge.Target)).ToImmutableArray();
            return this.ArrangeInitial(full with { Nodes = nodes, Edges = edges, HasOmittedContent = full.HasOmittedContent || nodes.Length < full.Nodes.Length },
                new DiagramPoint(360, 270));
        }

        /// <summary>Creates the expanded model preview with a balanced grid and wider relationship gutters.</summary>
        /// <param name="roots">The canonical workspace roots.</param>
        /// <returns>The full bounded projection with initial presentation positions suited to exploration.</returns>
        public virtual DiagramProjection CreateFullForRoots(IReadOnlyList<IElement> roots) => this.ArrangeInitial(this.CreateForRoots(roots), new DiagramPoint(440, 320));

        /// <summary>Balances only initial positions; retained tab geometry and relationship identities remain untouched.</summary>
        /// <param name="projection">The newly created projection.</param>
        /// <param name="spacing">The initial horizontal and vertical gutters including node dimensions.</param>
        /// <returns>The same projection with an approximately square initial extent.</returns>
        private DiagramProjection ArrangeInitial(DiagramProjection projection, DiagramPoint spacing)
        {
            if (projection.Nodes.IsEmpty)
            {
                return projection;
            }

            spacing = new DiagramPoint(projection.Nodes.Max(node => node.Occurrence.Width) + spacing.X - DiagramLayoutMetrics.DefaultNodeWidth,
                projection.Nodes.Max(node => node.Occurrence.Height) + spacing.Y - DiagramLayoutMetrics.DefaultNodeHeight);
            var columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(projection.Nodes.Length * spacing.Y / spacing.X)));
            var layout = new GridDiagramLayout(new DiagramLayoutOptions { MaximumElements = this.Layout.MaximumElements, Columns = columns, Spacing = spacing });
            return projection with { Nodes = layout.Arrange(projection.Nodes) };
        }

        /// <summary>Projects a bounded explicit model slice without mutating canonical elements.</summary>
        /// <param name="elements">The explicit canonical elements requested by the caller.</param>
        /// <param name="name">The optional view-frame name.</param>
        /// <param name="omitted">Whether the caller already knows content was omitted.</param>
        /// <returns>The immutable projected view and its omission state.</returns>
        public DiagramProjection Create(IEnumerable<IElement> elements, string name = null, bool omitted = false) => this.CreateCore(elements, name, omitted, null);

        /// <summary>Projects a bounded slice with its canonical reference context.</summary>
        /// <param name="elements">The explicit canonical elements.</param>
        /// <param name="name">The optional view-frame name.</param>
        /// <param name="omitted">Whether content is already known to be omitted.</param>
        /// <param name="referenceSite">The optional canonical source supplying contextual names.</param>
        /// <returns>The immutable typed projection.</returns>
        protected virtual DiagramProjection CreateCore(IEnumerable<IElement> elements, string name, bool omitted, IElement referenceSite)
        {
            ArgumentNullException.ThrowIfNull(elements);
            var maximumElements = this.Layout.MaximumElements;
            var candidates = elements.Distinct<IElement>(ReferenceEqualityComparer.Instance).Take(maximumElements + 1).ToArray();
            omitted |= candidates.Length > maximumElements || candidates.Any(element => element is null);
            var source = candidates.Take(maximumElements).Where(element => element is not null).ToArray();
            var nodes = source.Where(element => element is IDefinition || element is not IRelationship and not IConnector).Select((element, index) => this.Node(element,
                index, referenceSite)).ToImmutableArray();
            var edges = this.ProjectEdges(source, nodes, ref omitted);

            return new(nodes, edges, name, omitted) { Kind = "general-view" };
        }
    }
}
