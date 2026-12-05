namespace McFacts.Protocol.Queries;

public sealed record BuildOrderEntry(
    string Name,
    int Layer,
    int Group,
    bool Recursive,
    int Score,
    string Tier,
    IReadOnlyList<string> Deps);
