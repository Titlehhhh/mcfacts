namespace McFacts.Protocol.Rag;

public sealed record ProtocolRagChunk(
    string Id,
    string OwnerKind,
    string OwnerId,
    string ChunkKind,
    string Path,
    string VersionRange,
    string Text,
    string[] Fields,
    string[] Kinds,
    string[] Categories,
    string[] SemanticHints,
    int TextCharCount,
    int EstimatedTokenCount,
    string ContentHash);
