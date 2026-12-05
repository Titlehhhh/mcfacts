using System;
using System.Collections.Generic;

namespace McFacts.Protocol.Repository;

public sealed class TypeLookup
{
    private readonly Dictionary<string, string> _byKey;

    public TypeLookup(IEnumerable<string> typeKeys)
    {
        _byKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in typeKeys)
            _byKey.TryAdd(key, key);
    }

    public string Resolve(string id)
    {
        var candidate = StripPrefix(id);
        return _byKey.TryGetValue(candidate, out var key) ? key : candidate;
    }

    public bool Contains(string id) => _byKey.ContainsKey(StripPrefix(id));

    public static string StripPrefix(string id) =>
        id.StartsWith(ProtocolIdPrefixes.Type, StringComparison.Ordinal) ? id[ProtocolIdPrefixes.Type.Length..] : id;
}
