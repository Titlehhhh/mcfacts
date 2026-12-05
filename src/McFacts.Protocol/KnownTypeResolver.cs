using System;
using System.Collections.Generic;
using System.Linq;

namespace McFacts.Protocol;

public sealed class KnownTypeResolver
{
    private readonly HashSet<string> _knownTypes;
    private readonly Dictionary<string, string> _aliases;

    public KnownTypeResolver(IEnumerable<string> knownTypes)
    {
        _knownTypes = knownTypes.ToHashSet(StringComparer.Ordinal);
        _aliases = _knownTypes
            .GroupBy(ProtodefTypeFacts.ShortTypeName, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);
    }

    public string Resolve(string typeName)
    {
        if (_knownTypes.Contains(typeName)) return typeName;
        return _aliases.TryGetValue(typeName, out var resolved) ? resolved : typeName;
    }
}
