using Protodef.Converters;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

public static class ProtodefTypeAnalyzer
{
    public static IReadOnlySet<string> GetTypeComposition(ProtodefType root)
    {
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        Collect(root, kinds);
        return kinds;
    }

    private static void Collect(ProtodefType type, HashSet<string> kinds)
    {
        kinds.Add(GetKindName(type));
        foreach (var (_, child) in type.Children)
            Collect(child, kinds);
    }

    public static string GetKindName(ProtodefType type) => type switch
    {
        ProtodefNumericType numeric => numeric.ProtodefName,
        ProtodefCustomType custom => custom.Name,
        _ => ProtodefTypeNames.KindNameOf(type)
    };
}
