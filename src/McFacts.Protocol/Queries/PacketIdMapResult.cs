namespace McFacts.Protocol.Queries;

public sealed record PacketIdMapResult(
    int ProtocolVersion,
    string? Ns,
    string? Direction,
    int Count,
    IReadOnlyList<PacketIdMapEntry> Packets);
