namespace McFacts.Protocol.Queries;

public sealed record DependencyResult(
    string Id,
    string Kind,
    string Path,
    IReadOnlyCollection<DependencySummary> Dependencies);
