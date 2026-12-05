namespace McFacts.Protocol.Loading;

public sealed record ProtocolDataOptions(
    int FromProtocol = 735,
    int ToProtocol = 777,
    int MaxDegreeOfParallelism = 1);
