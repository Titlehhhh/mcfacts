using System;
using Humanizer;

namespace McFacts.Protocol.Repository;

/// <summary>
/// The one canonical form of a type path used when a type history is keyed and when a type is
/// looked up by the name a packet field references.
/// </summary>
/// <remarks>
/// A single declared path is its own key. When several paths differ only by case, they are merged
/// into one history whose key is the first path with its last segment Pascalized
/// (<c>play.toClient.foo</c> → <c>play.toClient.Foo</c>). Lookup builds its candidates with the
/// same function, so a merged key is always resolvable.
/// </remarks>
public static class TypeKey
{
    public static string Canonicalize(string typeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeKey);

        var segments = typeKey.Split('.');
        segments[^1] = segments[^1].Pascalize();
        return string.Join('.', segments);
    }

    /// <summary>The key of a history group: the path itself when unique, otherwise its canonical form.</summary>
    public static string GroupKey(string firstPath, int pathCount) =>
        pathCount == 1 ? firstPath : Canonicalize(firstPath);
}
