namespace McFacts.Protocol.Graph;

public sealed record ProtocolGraphStats(
    int PacketCount,
    int NamedTypeCount,
    int NativeTypeCount,
    int ShapeCount,
    int EdgeCount,
    IReadOnlyCollection<ProtocolGraphRank> TopNamedTypes,
    IReadOnlyCollection<ProtocolGraphRank> TopShapes,
    IReadOnlyDictionary<string, int> PacketsByTier);
