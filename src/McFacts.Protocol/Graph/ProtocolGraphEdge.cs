namespace McFacts.Protocol.Graph;

public sealed record ProtocolGraphEdge(
    string Id,
    string From,
    string To,
    string Kind,
    string? FieldPath = null,
    string? VersionRange = null,
    string? Case = null);
