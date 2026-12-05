namespace McFacts.Protocol.Queries;

public sealed record DependencySummary(
    string TargetId,
    string TargetKind,
    string Label,
    string Path,
    int UsageCount,
    IReadOnlyCollection<string> VersionRanges,
    IReadOnlyCollection<string> FieldPaths);
