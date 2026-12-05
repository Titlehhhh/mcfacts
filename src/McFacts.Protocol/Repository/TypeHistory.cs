using System.Collections.Generic;
using Protodef;

namespace McFacts.Protocol.Repository;

public class TypeHistory
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public IReadOnlyDictionary<ProtocolRange, ProtodefType?> History { get; init; } =
        new Dictionary<ProtocolRange, ProtodefType?>();
}
