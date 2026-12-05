namespace McFacts.Protocol.Graph;

public sealed record ProtocolGraph(
    IReadOnlyCollection<ProtocolGraphNode> Nodes,
    IReadOnlyCollection<ProtocolGraphEdge> Edges,
    ProtocolGraphStats Stats);
