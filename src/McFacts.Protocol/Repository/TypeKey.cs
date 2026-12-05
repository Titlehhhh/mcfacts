using System;

namespace McFacts.Protocol.Repository;

public static class TypeKey
{
    public static string Canonicalize(string typeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeKey);

        var segments = typeKey.Split('.');
        segments[^1] = segments[^1].Pascalize();
        return string.Join('.', segments);
    }

    public static string GroupKey(string firstPath, int pathCount) =>
        pathCount == 1 ? firstPath : Canonicalize(firstPath);
}
