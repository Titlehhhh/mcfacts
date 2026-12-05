namespace McFacts.Protocol.Queries;

public sealed record BuildOrderResult(
    int TypeCount,
    int LayerCount,
    IReadOnlyList<BuildOrderEntry> Types);
