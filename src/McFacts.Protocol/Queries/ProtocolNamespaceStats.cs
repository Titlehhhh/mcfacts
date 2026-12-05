namespace McFacts.Protocol.Queries;

public sealed record ProtocolNamespaceStats(
    string Ns,
    int Total,
    int Tiny,
    int Easy,
    int Medium,
    int Heavy);
