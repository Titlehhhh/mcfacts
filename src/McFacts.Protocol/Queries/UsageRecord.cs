namespace McFacts.Protocol.Queries;

public sealed record UsageRecord(
    string OwnerId,
    string OwnerKind,
    string OwnerPath,
    string SourcePath,
    string TargetId,
    string TargetKind,
    string TargetPath,
    string TargetLabel,
    string VersionRange,
    string? FieldPath,
    string? Case);
