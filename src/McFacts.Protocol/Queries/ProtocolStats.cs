namespace McFacts.Protocol.Queries;

public sealed record ProtocolStats(
    int Total,
    ProtocolTierStats Tiers,
    IReadOnlyCollection<ProtocolNamespaceStats> ByNamespace,
    IReadOnlyCollection<ProtocolPacketStats> Packets);
