namespace McFacts.Protocol.Graph;

public sealed record ProtocolGraphNode(
    string Id,
    string Label,
    string Kind,
    int? ComplexityScore = null,
    string? Tier = null,
    string? Namespace = null,
    string? Direction = null,
    bool? Known = null,
    int ReuseCount = 0,
    IReadOnlyCollection<string>? VersionRanges = null);
