namespace McFacts.Protocol.Queries;

public sealed record UsageSummary(
    string TargetId,
    string TargetKind,
    string Label,
    string Path,
    int UsageCount,
    int OwnerCount,
    IReadOnlyCollection<string> VersionRanges);
