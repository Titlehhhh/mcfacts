namespace McFacts.Protocol.Repository;

public sealed record ProtocolVersionEntry(int Protocol, IReadOnlyList<string> Versions);
