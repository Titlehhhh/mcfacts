using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using Protodef;

namespace McFacts.Protocol;

/// <summary>
/// Facts about the ProtoDef type tree: which kind names are shapes or native/primitive leaves,
/// one pre-order walk over the children, and the small path/name helpers every consumer used to
/// carry its own copy of.
/// </summary>
/// <remarks>
/// The consumers (<c>usage</c>, <c>graph</c>, <c>chunks</c>) differ in what they record, not in
/// how they walk the tree or classify a kind, so those two things live here once.
/// </remarks>
public static class ProtodefTypeFacts
{
    /// <summary>
    /// Kind names that carry structure (children) rather than a wire value. <c>cus_switch</c> is
    /// the parameterized switch; everything else matches <see cref="ProtodefTypeAnalyzer"/>.
    /// </summary>
    public static readonly FrozenSet<string> ShapeKinds = new[]
    {
        "container",
        "array",
        "buffer",
        "switch",
        "cus_switch",
        "mapper",
        "bitfield",
        "bitflags",
        "option",
        "loop",
        "topBitSetTerminatedArray",
        "registryEntryHolder",
        "registryEntryHolderSet"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Kind names whose value is written directly by the wire format rather than by a named type.
    /// <c>pstring</c> belongs here even though it has a child count type: it is a leaf to the
    /// named-type graph.
    /// </summary>
    public static readonly FrozenSet<string> PrimitiveKinds = new[]
    {
        "varint", "varlong", "bool", "void", "string", "pstring",
        "i8", "u8", "i16", "u16", "i32", "u32", "i64", "u64", "f32", "f64",
        "li8", "lu8", "li16", "lu16", "li32", "lu32", "li64", "lu64", "lf32", "lf64"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="kind"/> is one of the structural kinds.</summary>
    public static bool IsShape(string kind) => ShapeKinds.Contains(kind);

    /// <summary>Whether <paramref name="kind"/> is a native/primitive leaf.</summary>
    public static bool IsPrimitive(string kind) => PrimitiveKinds.Contains(kind);

    /// <summary>The ProtoDef kind name of a node; the single door to <see cref="ProtodefTypeAnalyzer"/>.</summary>
    public static string KindName(ProtodefType type) => ProtodefTypeAnalyzer.GetKindName(type);

    /// <summary>
    /// Walks <paramref name="root"/> depth-first in child order. <paramref name="visit"/> is called
    /// before the node's children; <paramref name="childPath"/> turns the parent path and the child
    /// key into the child path, so each consumer keeps its own path syntax. A node deeper than
    /// <paramref name="maxDepth"/> is not visited at all.
    /// </summary>
    public static void VisitAll(
        ProtodefType root,
        string rootPath,
        Func<string, string?, string> childPath,
        Action<ProtodefType, string, int> visit,
        int maxDepth = int.MaxValue)
    {
        Walk(root, rootPath, 0);

        void Walk(ProtodefType type, string path, int depth)
        {
            if (depth > maxDepth) return;

            visit(type, path, depth);

            foreach (var (key, child) in type.Children)
                Walk(child, childPath(path, key), depth + 1);
        }
    }

    /// <summary>The path segment a child key adds in dotted form; anonymous fields use <c>_</c>.</summary>
    public static string DottedChildPath(string parentPath, string? childKey) =>
        string.IsNullOrEmpty(parentPath) ? childKey ?? "_" : parentPath + "." + (childKey ?? "_");

    /// <summary>The last dot-separated segment of a type name.</summary>
    public static string ShortTypeName(string typeName)
    {
        var index = typeName.LastIndexOf('.');
        return index >= 0 ? typeName[(index + 1)..] : typeName;
    }

    /// <summary>
    /// The switch-case label of a field path: the last segment, unless that segment is a structural
    /// key (<c>type</c>, <c>countType</c>, <c>default</c>) or there is none.
    /// </summary>
    public static string? TryGetSwitchCase(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var last = path.Split('.').LastOrDefault();
        return last is "type" or "countType" or "default" or null ? null : last;
    }

    /// <summary>The display label of a protocol range.</summary>
    public static string RangeLabel(ProtocolRange range) => range.ToString();

    /// <summary>Whether a packet namespace is selected by the optional namespace/direction filters.</summary>
    public static bool MatchesNamespace(string packetNamespace, string? ns, string? direction)
    {
        if (!string.IsNullOrWhiteSpace(ns) && !packetNamespace.StartsWith(ns + ".", StringComparison.Ordinal)) return false;
        if (!string.IsNullOrWhiteSpace(direction) && !packetNamespace.EndsWith("." + direction, StringComparison.Ordinal)) return false;
        return true;
    }

    /// <summary>An empty path is no path at all.</summary>
    public static string? EmptyToNull(string value) => string.IsNullOrEmpty(value) ? null : value;
}

/// <summary>
/// Resolves a kind name to the full named type it refers to. Several declarations can share a
/// short name, so a short name resolves only when it is unambiguous; a full name always wins.
/// </summary>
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
