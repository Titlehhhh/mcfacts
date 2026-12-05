namespace McFacts.Protocol.Queries;

public sealed record ProtocolVersionsResult(
    int Count,
    int From,
    int To,
    IReadOnlyList<ProtocolVersionEntryResult> Protocols);
