using System;
using System.Collections.Generic;

namespace McFacts.Protocol.Graph;

internal sealed class GraphBuildContext
{
    public GraphBuildContext(string? ns) => Namespace = ns;

    public string? Namespace { get; }

    public Dictionary<string, ProtocolGraphNode> Nodes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ProtocolGraphEdge> Edges { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, HashSet<string>> NamedTypePacketRefs { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, HashSet<string>> ShapeOwners { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, int> PacketsByTier { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, HashSet<string>> NodeRanges { get; } = new(StringComparer.Ordinal);
}
