using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using Protodef;

namespace McFacts.Protocol;

public static class ProtodefTypeFacts
{
    public const string VoidKind = "void";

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

    public static readonly FrozenSet<string> PrimitiveKinds = new[]
    {
        "varint", "varlong", "bool", "void", "string", "pstring",
        "i8", "u8", "i16", "u16", "i32", "u32", "i64", "u64", "f32", "f64",
        "li8", "lu8", "li16", "lu16", "li32", "lu32", "li64", "lu64", "lf32", "lf64"
    }.ToFrozenSet(StringComparer.Ordinal);

    public static bool IsShape(string kind) => ShapeKinds.Contains(kind);

    public static bool IsPrimitive(string kind) => PrimitiveKinds.Contains(kind);

    public static string KindName(ProtodefType type) => ProtodefTypeAnalyzer.GetKindName(type);

    public static void VisitAll(
        ProtodefType root,
        string rootPath,
        Func<string, string?, string> childPath,
        Action<ProtodefType, string, int, string?> visit,
        int maxDepth = int.MaxValue)
    {
        Walk(root, rootPath, 0, switchCase: null);

        void Walk(ProtodefType type, string path, int depth, string? switchCase)
        {
            if (depth > maxDepth) return;

            visit(type, path, depth, switchCase);

            foreach (var (key, child) in type.Children)
                Walk(child, childPath(path, key), depth + 1, SwitchCaseOf(type, key));
        }
    }

    private static string? SwitchCaseOf(ProtodefType parent, string? childKey)
    {
        if (parent is not Protodef.Enumerable.ProtodefSwitch) return null;
        return childKey is null or "default" ? null : childKey;
    }

    public static string DottedChildPath(string parentPath, string? childKey) =>
        string.IsNullOrEmpty(parentPath) ? childKey ?? "_" : parentPath + "." + (childKey ?? "_");

    public static string ShortTypeName(string typeName)
    {
        var index = typeName.LastIndexOf('.');
        return index >= 0 ? typeName[(index + 1)..] : typeName;
    }

    public static string RangeLabel(ProtocolRange range) => range.ToString();

    public static bool MatchesNamespace(string packetNamespace, string? ns, string? direction)
    {
        if (!string.IsNullOrWhiteSpace(ns)
            && !packetNamespace.Equals(ns, StringComparison.Ordinal)
            && !packetNamespace.StartsWith(ns + ".", StringComparison.Ordinal)) return false;
        if (!string.IsNullOrWhiteSpace(direction) && !packetNamespace.EndsWith("." + direction, StringComparison.Ordinal)) return false;
        return true;
    }

    public static string? EmptyToNull(string value) => string.IsNullOrEmpty(value) ? null : value;
}
