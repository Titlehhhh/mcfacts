using System.Collections.Generic;

namespace McFacts.Protocol.Rag;

public sealed record ProtocolRagChunkSet(IReadOnlyCollection<ProtocolRagChunk> Chunks);
