// ------------------------------------------------------------------------------------------------
// <copyright file="DiagramProjector.cs" company="Starion Group S.A.">
//
//   Copyright 2026 Starion Group S.A.
//   SPDX-License-Identifier: Apache-2.0
//
// </copyright>
// ------------------------------------------------------------------------------------------------

namespace Mycelium.Bloom.ViewModel.Diagram
{
    using System.Collections.Immutable;
    using System.Runtime.CompilerServices;

    using Mycelium.Bloom.Model.Diagram;

    using SysML2.NET.Core.POCO.Core.Features;
    using SysML2.NET.Core.POCO.Kernel.Connectors;
    using SysML2.NET.Core.POCO.Root.Annotations;
    using SysML2.NET.Core.POCO.Root.Elements;
    using SysML2.NET.Core.POCO.Root.Namespaces;
    using SysML2.NET.Core.POCO.Systems.Attributes;
    using SysML2.NET.Core.POCO.Systems.DefinitionAndUsage;

    /// <summary>Shares canonical node, connector, relationship and annotation projection between diagram kinds.</summary>
    public abstract class DiagramProjector : IDiagramElementProjector
    {
        /// <summary>Identifies an edge without conflating canonical endpoint features.</summary>
        /// <param name="Element">The canonical relationship or annotation.</param>
        /// <param name="Source">The source occurrence identity.</param>
        /// <param name="Target">The target occurrence identity.</param>
        /// <param name="SourceFeature">The canonical source feature.</param>
        /// <param name="TargetFeature">The canonical target feature.</param>
        private readonly record struct EdgeIdentity(IElement Element, Guid Source, Guid Target, IElement SourceFeature, IElement TargetFeature);

        /// <summary>Preserves exact SDK references while deduplicating one projection operation.</summary>
        private static readonly IEqualityComparer<EdgeIdentity> edgeIdentityComparer = EqualityComparer<EdgeIdentity>.Create(
            (left, right) => ReferenceEquals(left.Element, right.Element) && left.Source == right.Source && left.Target == right.Target
                && ReferenceEquals(left.SourceFeature, right.SourceFeature) && ReferenceEquals(left.TargetFeature, right.TargetFeature),
            identity => HashCode.Combine(ReferenceHash(identity.Element), identity.Source, identity.Target,
                ReferenceHash(identity.SourceFeature), ReferenceHash(identity.TargetFeature)));

        /// <summary>The registered node policies in deterministic fallback order.</summary>
        private readonly IDiagramNodeFactory[] factories;

        /// <summary>The registered edge policies in deterministic fallback order.</summary>
        private readonly IDiagramEdgeFactory[] edgeFactories;

        /// <summary>Gets the reusable bound and initial-placement strategy.</summary>
        protected IDiagramLayout Layout { get; }

        /// <summary>Creates projection infrastructure over canonical SDK-type policies.</summary>
        /// <param name="factories">The registered node policies.</param>
        /// <param name="edgeFactories">The optional registered relationship policies.</param>
        /// <param name="layout">The optional initial-layout strategy.</param>
        protected DiagramProjector(IEnumerable<IDiagramNodeFactory> factories, IEnumerable<IDiagramEdgeFactory> edgeFactories = null, IDiagramLayout layout = null)
        {
            ArgumentNullException.ThrowIfNull(factories);
            this.factories = factories.ToArray();
            this.edgeFactories = (edgeFactories ?? DiagramEdgeFactories.CreateDefault()).ToArray();
            this.Layout = layout ?? new GridDiagramLayout();
        }

        /// <summary>Projects shared relationships against canonical references already represented by node occurrences.</summary>
        /// <param name="source">The bounded canonical source slice.</param>
        /// <param name="nodes">The typed graphical node occurrences.</param>
        /// <param name="omitted">Receives any unsupported or unavailable requested content.</param>
        /// <returns>The supported binary relationships and annotation links.</returns>
        protected virtual ImmutableArray<DiagramEdgePresentation> ProjectEdges(IElement[] source, ImmutableArray<DiagramNodePresentation> nodes, ref bool omitted)
        {
            var lookup = CreateOccurrenceLookup(nodes);
            var edges = ImmutableArray.CreateBuilder<DiagramEdgePresentation>();
            var relationships = source.OfType<IRelationship>().Concat(source.SelectMany(element => element.OwnedRelationship))
                .Distinct<IRelationship>(ReferenceEqualityComparer.Instance);
            omitted = this.ProjectConnectors(omitted, source, lookup, edges);
            var representedConnectors = new HashSet<IElement>(edges.Select(edge => edge.Element), ReferenceEqualityComparer.Instance);
            omitted = this.ProjectRelationships(omitted, relationships, source, lookup, edges, representedConnectors);
            omitted = this.ProjectAnnotations(omitted, source.OfType<IComment>(), lookup, edges);

            return edges.ToImmutable();
        }

        /// <summary>Resolves a registered descriptor using the same specific-first dispatch as node and keyword policies.</summary>
        /// <param name="element">The canonical SDK element.</param>
        /// <returns>The descriptor, or null for unsupported notation.</returns>
        public DiagramEdgeNotation GetEdgeNotation(IElement element)
        {
            ArgumentNullException.ThrowIfNull(element);
            return TypeDispatch.Find(this.edgeFactories, element.GetType(), factory => factory.ElementType)?.Create(element);
        }

        /// <summary>Registers canonical node and boundary references while preserving standalone occurrence precedence.</summary>
        /// <param name="nodes">The typed occurrences in projection order.</param>
        /// <returns>The canonical-reference lookup used by relationship and annotation endpoints.</returns>
        private static Dictionary<IElement, Guid> CreateOccurrenceLookup(ImmutableArray<DiagramNodePresentation> nodes)
        {
            var lookup = new Dictionary<IElement, Guid>(ReferenceEqualityComparer.Instance);

            foreach (var occurrence in nodes.Select(node => node.Occurrence))
            {
                lookup.TryAdd(occurrence.Element, occurrence.Id);
            }

            foreach (var shell in nodes.OfType<DiagramShellPresentation>())
            {
                foreach (var boundary in shell.Boundary)
                {
                    lookup.TryAdd(boundary.Element, shell.Occurrence.Id);
                }
            }

            return lookup;
        }

        /// <summary>Projects represented annotation targets and retains explicit omission state.</summary>
        /// <param name="omitted">Whether requested content is already known to be omitted.</param>
        /// <param name="comments">The canonical comments in projection order.</param>
        /// <param name="lookup">The canonical-reference mapping to node occurrences.</param>
        /// <param name="edges">The builder receiving supported annotation edges.</param>
        /// <returns>Whether any requested content remains omitted.</returns>
        private bool ProjectAnnotations(bool omitted, IEnumerable<IComment> comments, Dictionary<IElement, Guid> lookup,
            ImmutableArray<DiagramEdgePresentation>.Builder edges)
        {
            foreach (var comment in comments)
            {
                var notation = this.GetEdgeNotation(comment);

                foreach (var target in comment.annotatedElement)
                {
                    if (notation is not null && lookup.TryGetValue(comment, out var from) && lookup.TryGetValue(target, out var to))
                    {
                        edges.Add(new(Guid.NewGuid(), comment, from, to, notation, notation.Label, SourceFeature: comment, TargetFeature: target));
                    }
                    else
                    {
                        omitted = true;
                    }
                }
            }

            return omitted;
        }

        /// <summary>Projects supported binary relationships and reports omitted or unavailable endpoints.</summary>
        /// <param name="omitted">Whether the caller already knows content was omitted.</param>
        /// <param name="relationships">The distinct canonical relationships in the requested slice.</param>
        /// <param name="source">The canonical source slice or source occurrence adapter.</param>
        /// <param name="lookup">The mapping from canonical object references to graphical occurrence identities.</param>
        /// <param name="edges">The builder receiving supported edge presentations.</param>
        /// <param name="representedConnectors">The canonical connectors already represented by their usage edges.</param>
        /// <returns>Whether content remains omitted after relationship projection.</returns>
        private bool ProjectRelationships(bool omitted, IEnumerable<IRelationship> relationships, IElement[] source, Dictionary<IElement, Guid> lookup,
            ImmutableArray<DiagramEdgePresentation>.Builder edges, HashSet<IElement> representedConnectors)
        {
            foreach (var relationship in relationships)
            {
                omitted |= this.ProjectRelationship(relationship, source, lookup, edges, representedConnectors);
            }

            return omitted;
        }

        /// <summary>Projects one supported binary relationship, preserving canonical direction.</summary>
        /// <param name="relationship">The canonical SDK relationship.</param>
        /// <param name="source">The explicit requested slice.</param>
        /// <param name="lookup">The mapping from canonical references to occurrence identities.</param>
        /// <param name="edges">Receives the supported relationship presentation.</param>
        /// <param name="representedConnectors">The canonical connectors already represented by their usage edges.</param>
        /// <returns>Whether this relationship has requested content that cannot be represented.</returns>
        private bool ProjectRelationship(IRelationship relationship, IElement[] source, Dictionary<IElement, Guid> lookup,
            ImmutableArray<DiagramEdgePresentation>.Builder edges, HashSet<IElement> representedConnectors)
        {
            if (relationship is IConnector)
            {
                return false;
            }

            // Connector ends and typing are already represented by the edge declaration and end labels.

            if (relationship.OwningRelatedElement is IConnector && relationship is IEndFeatureMembership or IFeatureTyping)
            {
                return false;
            }

            if (relationship is IMembership inlineMember && IsInlineAttribute(inlineMember, source, lookup))
            {
                return false;
            }

            var notation = this.GetEdgeNotation(relationship);

            if (notation is null)
            {
                return HasOmittedRelationshipContent(relationship, source, representedConnectors);
            }

            var sources = relationship is IMembership membership ? new IElement[] { membership.membershipOwningNamespace } : relationship.Source.ToArray();
            var targets = relationship is IMembership member ? new[] { member.MemberElement } : relationship.Target.ToArray();

            if (sources.Length != 1 || targets.Length != 1)
            {
                return true;
            }

            var start = sources[0];
            var end = targets[0];

            if (start is null || end is null || !lookup.TryGetValue(start, out var from) || !lookup.TryGetValue(end, out var to))
            {
                return true;
            }

            if (from == to && relationship is IMembership)
            {
                return false;
            }

            edges.Add(new DiagramEdgePresentation(Guid.NewGuid(), relationship, from, to, notation, notation.Label, SourceFeature: start, TargetFeature: end));

            return false;
        }

        /// <summary>Reports requested content that has no supported standalone relationship notation.</summary>
        /// <param name="relationship">The canonical relationship without a supported edge kind.</param>
        /// <param name="source">The explicit requested slice.</param>
        /// <param name="representedConnectors">The canonical connectors already represented by their usage edges.</param>
        /// <returns>Whether the relationship has unrepresented requested content.</returns>
        private static bool HasOmittedRelationshipContent(IRelationship relationship, IElement[] source, HashSet<IElement> representedConnectors)
        {
            if (relationship is IOwningMembership ownedMember)
            {
                // Namespace ownership has distinct BNF notation; a displayed node is not an ownership edge.
                // A connector, however, is represented by its usage edge rather than a separate node.
                return ownedMember.MemberElement is not IConnector
                    || !representedConnectors.Contains(ownedMember.MemberElement);
            }

            return relationship is not IDefinition and not IConnector && source.Any(element => ReferenceEquals(element, relationship));
        }

        /// <summary>Checks whether an attribute membership is already shown in a visible node's textual compartment.</summary>
        /// <param name="membership">The canonical membership being projected.</param>
        /// <param name="source">The explicit slice whose non-relationship elements have node occurrences.</param>
        /// <param name="lookup">The represented nodes and boundary features keyed by canonical reference.</param>
        /// <returns>Whether the attribute is inline rather than an independently requested occurrence.</returns>
        private static bool IsInlineAttribute(IMembership membership, IElement[] source, Dictionary<IElement, Guid> lookup)
        {
            return membership.MemberElement is IAttributeUsage && !lookup.ContainsKey(membership.MemberElement)
                && membership.membershipOwningNamespace is { } owner && lookup.ContainsKey(owner)
                && source.Any(element => ReferenceEquals(element, owner) && element is not IConnector);
        }

        /// <summary>Projects binary connections and bindings without approximating specialized flows.</summary>
        /// <param name="omitted">Whether the caller already knows content was omitted.</param>
        /// <param name="source">The canonical source slice or source occurrence adapter.</param>
        /// <param name="lookup">The mapping from canonical object references to graphical occurrence identities.</param>
        /// <param name="edges">The builder receiving supported edge presentations.</param>
        /// <returns>Whether content remains omitted after connector projection.</returns>
        private bool ProjectConnectors(bool omitted, IElement[] source, Dictionary<IElement, Guid> lookup, ImmutableArray<DiagramEdgePresentation>.Builder edges)
        {
            foreach (var connector in source.OfType<IConnector>())
            {
                var notation = this.GetEdgeNotation(connector);

                if (notation is null)
                {
                    omitted = true;

                    continue;
                }

                var ends = connector.relatedFeature.ToArray();

                if (ends.Length != 2 || !lookup.TryGetValue(ends[0], out var from) || !lookup.TryGetValue(ends[1], out var to))
                {
                    omitted = true;

                    continue;
                }

                var connectorEnds = connector.connectorEnd.ToArray();
                edges.Add(new(Guid.NewGuid(), connector, from, to, notation, notation.Label,
                    connectorEnds.Length == 2 ? EndLabel(connectorEnds[0]) : null,
                    connectorEnds.Length == 2 ? EndLabel(connectorEnds[1]) : null, ends[0], ends[1]));
            }

            return omitted;
        }

        /// <summary>Formats optional connector-end notation using canonical SDK metadata.</summary>
        /// <param name="end">The canonical connector end.</param>
        /// <returns>The role, SDK multiplicity and ordering adornment for that end.</returns>
        private static DiagramEndLabel EndLabel(IFeature end)
        {
            return new DiagramEndLabel(end.DeclaredName, ElementPresentation.GetMultiplicity(end), end.IsOrdered ? "{ordered}" : null);
        }

        /// <summary>Checks node support, diagram-local uniqueness and capacity without allocating presentation.</summary>
        /// <param name="projection">The retained immutable slice.</param>
        /// <param name="element">The borrowed canonical object.</param>
        /// <returns>Whether the element supports its first node occurrence in this projection.</returns>
        public bool CanAddElement(DiagramProjection projection, IElement element) => element is not null
            and not (IRelationship and not IDefinition) and not IConnector && projection.Nodes.Length < this.Layout.MaximumElements
            && this.GetElementDropRejectionReason(projection, element) is null;

        /// <summary>Explains why an offered canonical element cannot be placed again in this diagram.</summary>
        /// <param name="projection">The immutable slice defining node placement uniqueness.</param>
        /// <param name="element">The borrowed canonical element, or null when no element is offered.</param>
        /// <returns>The duplicate-placement message, or null when the element is not already a node.</returns>
        public string GetElementDropRejectionReason(DiagramProjection projection, IElement element) => element is not null
            && projection.Nodes.Any(node => ReferenceEquals(node.Occurrence.Element, element))
                ? "This element is already present in this diagram." : null;

        /// <summary>Adds graphical notation using the existing SDK-type policies and canonical relationship projection.</summary>
        /// <param name="projection">The retained immutable slice.</param>
        /// <param name="element">The canonical object borrowed from the Browser.</param>
        /// <param name="position">The finite model-space position.</param>
        /// <param name="occurrenceId">The exact newly created occurrence identity, or an empty identity on rejection.</param>
        /// <returns>The extended projection, or null for an unsupported, already placed element or a full view.</returns>
        public virtual DiagramProjection AddElement(DiagramProjection projection, IElement element, DiagramPoint position, out Guid occurrenceId)
        {
            occurrenceId = Guid.Empty;

            if (!this.CanAddElement(projection, element) || !double.IsFinite(position.X) || !double.IsFinite(position.Y))
            {
                return null;
            }

            var node = this.Node(element);
            node = node with { Occurrence = node.Occurrence with { X = position.X, Y = position.Y } };
            occurrenceId = node.Occurrence.Id;
            var nodes = projection.Nodes.Add(node);
            var source = this.RelationshipSources(projection, nodes);
            var omitted = projection.HasOmittedContent;
            var edges = projection.Edges.ToBuilder();
            var lookup = CreateAllOccurrenceLookup(nodes);
            var addedEndpoints = lookup.Where(pair => pair.Value.Any(occurrence => occurrence.Id == node.Occurrence.Id))
                .Select(pair => pair.Key).ToHashSet<IElement>(ReferenceEqualityComparer.Instance);
            var identities = new HashSet<EdgeIdentity>(projection.Edges.Select(edge => new EdgeIdentity(edge.Element, edge.Source, edge.Target,
                edge.SourceFeature, edge.TargetFeature)), edgeIdentityComparer);
            var elementsByOccurrence = nodes.ToDictionary(candidate => candidate.Occurrence.Id, candidate => candidate.Occurrence.Element);

            foreach (var edge in this.ProjectEdges(source, nodes, ref omitted))
            {
                var sourceElement = edge.SourceFeature ?? elementsByOccurrence[edge.Source];
                var targetElement = edge.TargetFeature ?? elementsByOccurrence[edge.Target];
                var sources = lookup[sourceElement];
                var targets = lookup[targetElement];

                if (addedEndpoints.Contains(sourceElement))
                {
                    foreach (var target in targets)
                    {
                        AddOccurrenceEdge(edge, node.Occurrence, target, identities, edges);
                    }
                }

                if (addedEndpoints.Contains(targetElement))
                {
                    foreach (var sourceOccurrence in sources.Where(occurrence => occurrence.Id != node.Occurrence.Id))
                    {
                        AddOccurrenceEdge(edge, sourceOccurrence, node.Occurrence, identities, edges);
                    }
                }
            }

            return projection with { Nodes = nodes, Edges = edges.ToImmutable(), HasOmittedContent = omitted };
        }

        /// <summary>Adds one previously unrepresented relationship occurrence without rebuilding retained edges.</summary>
        /// <param name="edge">The existing canonical relationship notation.</param>
        /// <param name="from">The represented source occurrence.</param>
        /// <param name="to">The represented target occurrence.</param>
        /// <param name="identities">The operation-local index of relationship, occurrence and feature identities.</param>
        /// <param name="edges">The retained presentations and newly required edges.</param>
        private static void AddOccurrenceEdge(DiagramEdgePresentation edge, DiagramOccurrence from, DiagramOccurrence to,
            HashSet<EdgeIdentity> identities, ImmutableArray<DiagramEdgePresentation>.Builder edges)
        {
            if (identities.Add(new EdgeIdentity(edge.Element, from.Id, to.Id, edge.SourceFeature, edge.TargetFeature)))
            {
                edges.Add(edge with { Id = Guid.NewGuid(), Source = from.Id, Target = to.Id });
            }
        }

        /// <summary>Maps each canonical endpoint to all applicable occurrences, preserving standalone precedence.</summary>
        /// <param name="nodes">The graphical nodes and their canonical boundary features.</param>
        /// <returns>The operation-local occurrence lookup; no semantic state is retained.</returns>
        private static Dictionary<IElement, List<DiagramOccurrence>> CreateAllOccurrenceLookup(ImmutableArray<DiagramNodePresentation> nodes)
        {
            var lookup = new Dictionary<IElement, List<DiagramOccurrence>>(ReferenceEqualityComparer.Instance);
            var standalone = new HashSet<IElement>(nodes.Select(node => node.Occurrence.Element), ReferenceEqualityComparer.Instance);

            foreach (var occurrence in nodes.Select(node => node.Occurrence))
            {
                Add(occurrence.Element, occurrence);
            }

            foreach (var shell in nodes.OfType<DiagramShellPresentation>())
            {
                foreach (var feature in shell.Boundary.Select(boundary => boundary.Element).Distinct<IElement>(ReferenceEqualityComparer.Instance)
                    .Where(element => !standalone.Contains(element)))
                {
                    Add(feature, shell.Occurrence);
                }
            }

            return lookup;

            void Add(IElement element, DiagramOccurrence occurrence)
            {
                if (!lookup.TryGetValue(element, out var occurrences))
                {
                    occurrences = [];
                    lookup.Add(element, occurrences);
                }

                occurrences.Add(occurrence);
            }
        }

        /// <summary>Hashes a borrowed reference without invoking SDK value-identity behavior.</summary>
        /// <param name="element">The canonical reference, or null for an implicit endpoint.</param>
        /// <returns>The runtime reference hash, or zero for null.</returns>
        private static int ReferenceHash(IElement element) => element is null ? 0 : RuntimeHelpers.GetHashCode(element);

        /// <summary>Finds supported existing relationships within the represented elements' canonical ownership graphs.</summary>
        /// <param name="projection">The retained canonical relationship references.</param>
        /// <param name="nodes">The current graphical occurrences.</param>
        /// <returns>The reference-distinct source slice for existing relationship policies.</returns>
        private IElement[] RelationshipSources(DiagramProjection projection, ImmutableArray<DiagramNodePresentation> nodes)
        {
            var source = new HashSet<IElement>(projection.Edges.Select(edge => edge.Element), ReferenceEqualityComparer.Instance);
            var represented = new HashSet<IElement>(nodes.Select(node => node.Occurrence.Element)
                .Concat(nodes.OfType<DiagramShellPresentation>().SelectMany(node => node.Boundary.Select(boundary => boundary.Element))), ReferenceEqualityComparer.Instance);
            source.UnionWith(nodes.Select(node => node.Occurrence.Element));
            var visitedRelationships = new HashSet<IRelationship>(ReferenceEqualityComparer.Instance);
            var roots = nodes.Select(node => node.Occurrence.Element).Distinct<IElement>(ReferenceEqualityComparer.Instance).Select(OwnershipRoot);

            foreach (var element in OwnedElements(roots))
            {
                if (element is IConnector connector && visitedRelationships.Add(connector) && this.HasRepresentedEndpoints(connector, represented))
                {
                    source.Add(connector);
                }

                foreach (var relationship in element.OwnedRelationship.Where(relationship => visitedRelationships.Add(relationship)
                    && this.HasRepresentedEndpoints(relationship, represented)))
                {
                    source.Add(relationship);
                }
            }

            return source.ToArray();
        }

        /// <summary>Checks registered non-membership notation without interpreting unsupported relationship semantics.</summary>
        /// <param name="relationship">The existing canonical relationship.</param>
        /// <param name="represented">The canonical nodes and boundary features available as graphical endpoints.</param>
        /// <returns>Whether the existing relationship connects represented elements.</returns>
        private bool HasRepresentedEndpoints(IRelationship relationship, HashSet<IElement> represented)
        {
            if (relationship is IMembership || this.GetEdgeNotation(relationship) is null)
            {
                return false;
            }

            var endpoints = relationship is IConnector connector ? connector.relatedFeature.Cast<IElement>().ToArray()
                : relationship.Source.Concat(relationship.Target).ToArray();
            return endpoints.Length > 1 && endpoints.All(represented.Contains);
        }

        /// <summary>Visits each available owned element once without following relationship endpoints or imports.</summary>
        /// <param name="elements">The canonical roots of the requested ownership subtrees.</param>
        /// <returns>The reference-distinct canonical ownership closure.</returns>
        protected static IEnumerable<IElement> OwnedElements(IEnumerable<IElement> elements)
        {
            var pending = new Stack<IElement>(elements.Distinct<IElement>(ReferenceEqualityComparer.Instance));
            var visited = new HashSet<IElement>(ReferenceEqualityComparer.Instance);

            while (pending.TryPop(out var element))
            {
                if (!visited.Add(element))
                {
                    continue;
                }

                yield return element;

                foreach (var child in element.ownedElement)
                {
                    pending.Push(child);
                }
            }
        }

        /// <summary>Finds an element's available ownership root using canonical references.</summary>
        /// <param name="element">The represented canonical element.</param>
        /// <returns>The highest available owner, bounded by repeated canonical references.</returns>
        private static IElement OwnershipRoot(IElement element)
        {
            var visited = new HashSet<IElement>(ReferenceEqualityComparer.Instance) { element };

            while (element.owner is { } owner && visited.Add(owner))
            {
                element = owner;
            }

            return element;
        }

        /// <summary>Projects generic slots for one canonical definition, usage, package or annotation.</summary>
        /// <param name="element">The borrowed canonical SDK element.</param>
        /// <param name="index">The nonnegative position in the initial grid layout.</param>
        /// <param name="source">The optional canonical reference site.</param>
        /// <returns>The reusable node presentation with an independent occurrence identity.</returns>
        public virtual DiagramNodePresentation Node(IElement element, int index = 0, IElement source = null)
        {
            ArgumentNullException.ThrowIfNull(element);
            var factory = TypeDispatch.Find(this.factories, element.GetType(), candidate => candidate.ElementType)
                ?? throw new InvalidOperationException("No diagram node factory accepts this SDK element.");
            var occurrence = this.Layout.CreateOccurrence(element, index);

            return factory.Create(occurrence, source);
        }
    }
}
