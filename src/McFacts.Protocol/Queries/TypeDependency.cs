namespace McFacts.Protocol.Queries;

public sealed record TypeDependency(
    string Name,
    IReadOnlyList<string> Deps,
    bool SelfRecursive);
