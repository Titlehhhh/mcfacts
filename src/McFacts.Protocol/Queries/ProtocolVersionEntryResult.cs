namespace McFacts.Protocol.Queries;

public sealed record ProtocolVersionEntryResult(
    int Protocol,
    IReadOnlyList<string> Versions,
    string Display);
