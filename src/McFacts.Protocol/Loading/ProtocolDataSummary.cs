namespace McFacts.Protocol.Loading;

public sealed record ProtocolDataSummary(
    string MinecraftVersion,
    int ProtocolVersion,
    int ProtocolCount);
