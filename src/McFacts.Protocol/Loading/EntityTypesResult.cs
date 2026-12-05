namespace McFacts.Protocol.Loading;

public sealed record EntityTypesResult(
    int ProtocolVersion,
    string[] MinecraftVersions,
    string Source,
    int Count,
    EntityTypeEntry[] Entities);
