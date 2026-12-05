using System;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Complexity;
using McFacts.Protocol.Repository;

using ProtoCore;
using Protodef;
using Protodef.Enumerable;

namespace McFacts.Protocol.Graph;

public sealed class ProtocolGraphBuilder
{
    private const int TopRankCount = 25;
    private const int UnknownKindOrder = 9;

    private readonly IProtocolRepository _repository;
    private readonly ComplexityThresholds _thresholds;
    private readonly HashSet<string> _nativeTypes;
    private readonly HashSet<string> _knownTypes;
    private readonly KnownTypeResolver _knownTypeResolver;

    public ProtocolGraphBuilder(IProtocolRepository repository, ComplexityThresholds? thresholds = null)
    {
        _repository = repository;
        _thresholds = thresholds ?? new ComplexityThresholds();
        _nativeTypes = repository.GetNativeTypes().ToHashSet(StringComparer.Ordinal);
        _knownTypes = repository.GetTypes().ToHashSet(StringComparer.Ordinal);
        _knownTypeResolver = new KnownTypeResolver(_knownTypes);
    }

    public ProtocolGraph Build(string? ns = null, string? direction = null, bool includeTypeDefinitions = true)
    {
        var context = new GraphBuildContext(ns);

        foreach (var (packetNamespace, packets) in _repository.GetPackets().OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if (!ProtodefTypeFacts.MatchesNamespace(packetNamespace, ns, direction)) continue;

            foreach (var (packetName, packet) in packets.OrderBy(x => x.Key, StringComparer.Ordinal))
                AddPacket(context, packetNamespace, packetName, packet);
        }

        if (includeTypeDefinitions)
        {
            foreach (var typeId in _repository.GetTypes().OrderBy(x => x, StringComparer.Ordinal))
            {
                if (!MatchesTypeNamespace(context, typeId)) continue;
                AddTypeDefinition(context, typeId);
            }
        }

        var nodes = context.Nodes.Values
            .Select(n => n with
            {
                Label = ProtocolNodeLabels.ForId(n.Id),
                ReuseCount = n.Kind == ProtocolNodeKind.NamedType.GraphKind()
                    && context.NamedTypePacketRefs.TryGetValue(n.Id, out var refs)
                        ? refs.Count
                        : n.ReuseCount,
                VersionRanges = context.NodeRanges.TryGetValue(n.Id, out var ranges)
                    ? ranges.OrderBy(x => x, StringComparer.Ordinal).ToArray()
                    : n.VersionRanges
            })
            .OrderBy(n => KindOrder(n.Kind))
            .ThenByDescending(n => n.ReuseCount)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .ToArray();

        var edges = context.Edges.Values
            .OrderBy(e => e.From, StringComparer.Ordinal)
            .ThenBy(e => e.To, StringComparer.Ordinal)
            .ThenBy(e => e.FieldPath, StringComparer.Ordinal)
            .ThenBy(e => e.VersionRange, StringComparer.Ordinal)
            .ToArray();

        var stats = new ProtocolGraphStats(
            PacketCount: nodes.Count(n => n.Kind == ProtocolNodeKind.Packet.GraphKind()),
            NamedTypeCount: nodes.Count(n => n.Kind == ProtocolNodeKind.NamedType.GraphKind()),
            NativeTypeCount: nodes.Count(n => n.Kind == ProtocolNodeKind.NativeType.GraphKind()),
            ShapeCount: nodes.Count(n => n.Kind == ProtocolNodeKind.Shape.GraphKind()),
            EdgeCount: edges.Length,
            TopNamedTypes: context.NamedTypePacketRefs
                .Select(kv => new ProtocolGraphRank(kv.Key, ProtocolNodeLabels.ForId(kv.Key), kv.Value.Count))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Label, StringComparer.Ordinal)
                .Take(TopRankCount)
                .ToArray(),
            TopShapes: context.ShapeOwners
                .Select(kv => new ProtocolGraphRank(ShapeId(kv.Key), kv.Key, kv.Value.Count))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Label, StringComparer.Ordinal)
                .Take(TopRankCount)
                .ToArray(),
            PacketsByTier: new SortedDictionary<string, int>(context.PacketsByTier, StringComparer.Ordinal));

        return new ProtocolGraph(nodes, edges, stats);
    }

    private void AddPacket(GraphBuildContext context, string packetNamespace, string packetName, PacketDefinition packet)
    {
        var id = PacketId(packetNamespace, packetName);
        var score = PacketComplexityScorer.Compute(packet.History);
        var tier = _thresholds.Classify(score).ToLabel();
        Increment(context.PacketsByTier, tier);

        var parts = packetNamespace.Split('.', 2);
        AddNode(context, new ProtocolGraphNode(
            Id: id,
            Label: ProtocolNodeLabels.ForId(id),
            Kind: ProtocolNodeKind.Packet.GraphKind(),
            ComplexityScore: score,
            Tier: tier,
            Namespace: parts.ElementAtOrDefault(0),
            Direction: parts.ElementAtOrDefault(1),
            VersionRanges: packet.History.Keys.Select(ProtodefTypeFacts.RangeLabel).ToArray()));

        foreach (var (range, type) in packet.History)
        {
            AddRange(context, id, ProtodefTypeFacts.RangeLabel(range));
            if (type is null) continue;
            ScanTree(context, id, type.CreatePrimitiveResolvedCopy(), packetSourceId: id, range: ProtodefTypeFacts.RangeLabel(range), path: "");
        }
    }

    private void AddTypeDefinition(GraphBuildContext context, string typeId)
    {
        var history = _repository.GetTypeHistory(typeId);

        var score = PacketComplexityScorer.Compute(history.History);
        var tier = _thresholds.Classify(score).ToLabel();
        var nodeId = NamedTypeId(typeId);
        AddNode(context, new ProtocolGraphNode(
            Id: nodeId,
            Label: ProtocolNodeLabels.ForId(nodeId),
            Kind: ProtocolNodeKind.NamedType.GraphKind(),
            ComplexityScore: score,
            Tier: tier,
            Known: true,
            VersionRanges: history.History.Keys.Select(ProtodefTypeFacts.RangeLabel).ToArray()));

        foreach (var (range, type) in history.History)
        {
            AddRange(context, nodeId, ProtodefTypeFacts.RangeLabel(range));
            if (type is null) continue;
            ScanTree(context, nodeId, type.CreatePrimitiveResolvedCopy(), packetSourceId: null, range: ProtodefTypeFacts.RangeLabel(range), path: "");
        }
    }

    private void ScanTree(GraphBuildContext context, string ownerId, ProtodefType type, string? packetSourceId, string range, string path)
    {
        ProtodefTypeFacts.VisitAll(type, path, ProtodefTypeFacts.DottedChildPath, (node, nodePath, depth, switchCase) =>
        {
            var kindName = ProtodefTypeFacts.KindName(node);
            if (string.Equals(kindName, ProtodefTypeFacts.VoidKind, StringComparison.Ordinal)) return;

            var target = AddTypeNode(context, kindName);

            if (target is not null)
            {
                AddRange(context, target.Value.Id, range);
                AddEdge(context, ownerId, target.Value, nodePath, range, switchCase);

                if (packetSourceId is not null && target.Value.Kind == ProtocolNodeKind.NamedType)
                    AddNamedTypeRef(context, target.Value.Id, packetSourceId);
            }

            if (depth > 0 && ProtodefTypeFacts.IsShape(kindName))
                AddShapeOwner(context, kindName, ownerId);
        });
    }

    private GraphTarget? AddTypeNode(GraphBuildContext context, string kindName)
    {
        if (ProtodefTypeFacts.IsShape(kindName))
        {
            var id = ShapeId(kindName);
            AddNode(context, new ProtocolGraphNode(id, kindName, ProtocolNodeKind.Shape.GraphKind()));
            return new GraphTarget(id, ProtocolNodeKind.Shape);
        }

        if (ProtodefTypeFacts.IsPrimitive(kindName) || _nativeTypes.Contains(kindName))
        {
            var id = NativeId(kindName);
            AddNode(context, new ProtocolGraphNode(id, kindName, ProtocolNodeKind.NativeType.GraphKind()));
            return new GraphTarget(id, ProtocolNodeKind.NativeType);
        }

        var resolvedName = _knownTypeResolver.Resolve(kindName);
        if (!MatchesTypeNamespace(context, resolvedName)) return null;
        var known = _knownTypes.Contains(resolvedName);
        var nodeId = NamedTypeId(resolvedName);
        AddNode(context, new ProtocolGraphNode(nodeId, ProtocolNodeLabels.ForId(nodeId), ProtocolNodeKind.NamedType.GraphKind(), Known: known));
        return new GraphTarget(nodeId, ProtocolNodeKind.NamedType);
    }

    private bool MatchesTypeNamespace(GraphBuildContext context, string typeId) =>
        context.Namespace is null || ProtodefTypeFacts.MatchesNamespace(typeId, context.Namespace, null);

    private static void AddEdge(GraphBuildContext context, string from, GraphTarget target, string path, string range, string? switchCase)
    {
        var edgeKind = target.Kind.EdgeKind();
        var id = $"{from}->{target.Id}|{edgeKind}|{path}|{range}|{switchCase}";
        if (context.Edges.ContainsKey(id)) return;
        context.Edges[id] = new ProtocolGraphEdge(id, from, target.Id, edgeKind, ProtodefTypeFacts.EmptyToNull(path), range, switchCase);
    }

    private static void AddNode(GraphBuildContext context, ProtocolGraphNode node)
    {
        if (!context.Nodes.TryGetValue(node.Id, out var existing))
        {
            context.Nodes[node.Id] = node;
            return;
        }

        context.Nodes[node.Id] = existing with
        {
            ComplexityScore = existing.ComplexityScore ?? node.ComplexityScore,
            Tier = existing.Tier ?? node.Tier,
            Namespace = existing.Namespace ?? node.Namespace,
            Direction = existing.Direction ?? node.Direction,
            Known = existing.Known ?? node.Known
        };
    }

    private static void AddRange(GraphBuildContext context, string nodeId, string range)
    {
        if (!context.NodeRanges.TryGetValue(nodeId, out var ranges))
            context.NodeRanges[nodeId] = ranges = new HashSet<string>(StringComparer.Ordinal);
        ranges.Add(range);
    }

    private static void AddNamedTypeRef(GraphBuildContext context, string typeId, string packetSourceId)
    {
        if (!context.NamedTypePacketRefs.TryGetValue(typeId, out var refs))
            context.NamedTypePacketRefs[typeId] = refs = new HashSet<string>(StringComparer.Ordinal);
        refs.Add(packetSourceId);
    }

    private static void AddShapeOwner(GraphBuildContext context, string kindName, string ownerId)
    {
        if (!context.ShapeOwners.TryGetValue(kindName, out var owners))
            context.ShapeOwners[kindName] = owners = new HashSet<string>(StringComparer.Ordinal);
        owners.Add(ownerId);
    }

    private static void Increment(Dictionary<string, int> dictionary, string key)
    {
        dictionary[key] = dictionary.TryGetValue(key, out var value) ? value + 1 : 1;
    }

    private static string PacketId(string packetNamespace, string packetName) => $"{ProtocolIdPrefixes.Packet}{packetNamespace}.{packetName}";
    private static string NamedTypeId(string typeName) => $"{ProtocolIdPrefixes.Type}{typeName}";
    private static string NativeId(string typeName) => $"{ProtocolIdPrefixes.Native}{typeName}";
    private static string ShapeId(string kindName) => $"{ProtocolIdPrefixes.Shape}{kindName}";

    private static int KindOrder(string kind) =>
        kind == ProtocolNodeKind.Packet.GraphKind() ? 0 :
        kind == ProtocolNodeKind.NamedType.GraphKind() ? 1 :
        kind == ProtocolNodeKind.Shape.GraphKind() ? 2 :
        kind == ProtocolNodeKind.NativeType.GraphKind() ? 3 : UnknownKindOrder;
}
