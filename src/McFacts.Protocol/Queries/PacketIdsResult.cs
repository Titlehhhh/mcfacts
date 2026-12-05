namespace McFacts.Protocol.Queries;

public sealed record PacketIdsResult(
    string Id,
    string Name,
    IReadOnlyList<PacketIdRangeEntry> Ranges);
