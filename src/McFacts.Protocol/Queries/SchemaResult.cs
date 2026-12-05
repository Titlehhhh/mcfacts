namespace McFacts.Protocol.Queries;

public sealed record SchemaResult(
    string Id,
    string Name,
    string Schema,
    int ComplexityScore,
    string Tier);
