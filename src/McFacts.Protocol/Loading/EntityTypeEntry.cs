namespace McFacts.Protocol.Loading;

public sealed record EntityTypeEntry(
    int Id,
    string Name,
    string? DisplayName,
    string? Kind,
    string? Category,
    double? Width,
    double? Height);
