using Protodef;
using Protodef.Comparers;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Tests;

public class StructuralEqualityTests
{
    private static ProtodefType Build() =>
        TypeFactory.Parse(
            """
            ["container", [
              {"name": "a", "type": "varint"},
              {"name": "b", "type": ["switch", {"compareTo": "a", "fields": {"1": "u8"}, "default": "string"}]},
              {"anon": true, "type": ["array", {"type": "u8", "count": 3}]}
            ]]
            """);

    [Fact]
    public void StructurallyEqualTypesAreNotEqualByDefault()
    {
        var first = Build();
        var second = Build();

        Assert.NotSame(first, second);
        Assert.False(first.Equals(second));
        Assert.False(first == second);
    }

    [Fact]
    public void StructuralComparerTreatsEqualShapesAsEqual()
    {
        var first = Build();
        var second = Build();

        Assert.True(ProtodefTypeStructuralComparer.Instance.Equals(first, second));
        Assert.Equal(
            ProtodefTypeStructuralComparer.Instance.GetHashCode(first),
            ProtodefTypeStructuralComparer.Instance.GetHashCode(second));
    }

    [Fact]
    public void StructuralComparerSeesDifferences()
    {
        var first = Build();
        var different = TypeFactory.Parse("""["container", [{"name": "a", "type": "u8"}]]""");

        Assert.False(ProtodefTypeStructuralComparer.Instance.Equals(first, different));
    }

    [Fact]
    public void NullVersusEmptySwitchFieldsAreDifferentDiscoveries()
    {
        var withNull = (ProtodefSwitch)TypeFactory.Parse("""["switch", {"compareTo": "x"}]""");
        var withEmpty = (ProtodefSwitch)TypeFactory.Parse("""["switch", {"compareTo": "x", "fields": {}}]""");

        Assert.False(ProtodefTypeStructuralComparer.Instance.Equals(withNull, withEmpty));
    }

    [Fact]
    public void TypeMapsWithDifferentComparersCompareSymmetrically()
    {
        var ordinal = new Dictionary<string, ProtodefType>(StringComparer.Ordinal)
        {
            ["Value"] = new ProtodefVarInt()
        };
        var ignoreCase = new Dictionary<string, ProtodefType>(StringComparer.OrdinalIgnoreCase)
        {
            ["value"] = new ProtodefVarInt()
        };

        var left = new ProtodefSwitch { CompareTo = "x", Fields = ordinal };
        var right = new ProtodefSwitch { CompareTo = "x", Fields = ignoreCase };

        var forward = ProtodefTypeStructuralComparer.Instance.Equals(left, right);
        var backward = ProtodefTypeStructuralComparer.Instance.Equals(right, left);

        Assert.Equal(forward, backward);
        Assert.False(forward);
    }

    [Fact]
    public void MapperMappingsWithDifferentComparersCompareSymmetrically()
    {
        var ordinal = new Dictionary<string, string>(StringComparer.Ordinal) { ["Value"] = "v" };
        var ignoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["value"] = "v" };

        var left = new ProtodefMapper(new ProtodefVarInt(), ordinal);
        var right = new ProtodefMapper(new ProtodefVarInt(), ignoreCase);

        Assert.Equal(
            ProtodefTypeStructuralComparer.Instance.Equals(left, right),
            ProtodefTypeStructuralComparer.Instance.Equals(right, left));
    }

    public static TheoryData<string> NodeKinds => new()
    {
        "primitive",
        "number",
        "custom",
        "container",
        "bitfield",
        "bitflags",
        "buffer",
        "mapper",
        "array",
        "option",
        "pstring",
        "switch",
        "customSwitch",
        "topBitSetTerminatedArray",
        "registryEntryHolder",
        "registryEntryHolderSet",
        "loop",
        "namespace",
        "protocol"
    };

    [Theory]
    [MemberData(nameof(NodeKinds))]
    public void EqualNodesHaveEqualHashes(string kind)
    {
        var (left, right) = CreatePair(kind);
        var comparer = ProtodefTypeStructuralComparer.Instance;

        Assert.True(comparer.Equals(left, right));
        Assert.True(comparer.Equals(right, left));
        Assert.Equal(comparer.GetHashCode(left), comparer.GetHashCode(right));
    }

    [Fact]
    public void EqualNodesWithNullChildrenHaveEqualHashes()
    {
        var comparer = ProtodefTypeStructuralComparer.Instance;
        var pairs = new (ProtodefType Left, ProtodefType Right)[]
        {
            (new ProtodefArray { Type = null! }, new ProtodefArray { Type = null! }),
            (new ProtodefLoop { LoopName = "loop", Type = new ProtodefVarInt() },
                new ProtodefLoop { LoopName = "loop", Type = new ProtodefVarInt() }),
            (new ProtodefTopBitSetTerminatedArray { Type = null! }, new ProtodefTopBitSetTerminatedArray { Type = null! }),
            (new ProtodefSwitch { CompareTo = "x" }, new ProtodefSwitch { CompareTo = "x" }),
            (new ProtodefNamespace { Types = null! }, new ProtodefNamespace { Types = null! }),
            (new ProtodefProtocol(null!, new Dictionary<string, ProtodefNamespace>()),
                new ProtodefProtocol(null!, new Dictionary<string, ProtodefNamespace>()))
        };

        foreach (var (left, right) in pairs)
        {
            Assert.True(comparer.Equals(left, right));
            Assert.True(comparer.Equals(right, left));
            Assert.Equal(comparer.GetHashCode(left), comparer.GetHashCode(right));
        }
    }

    [Fact]
    public void HashDoesNotThrowForNullChildren()
    {
        ProtodefType[] nodes =
        [
            new ProtodefArray { Type = null! },
            new ProtodefLoop { LoopName = "loop", Type = new ProtodefVarInt() },
            new ProtodefTopBitSetTerminatedArray { Type = null! },
            new ProtodefSwitch { CompareTo = "x" },
            new ProtodefNamespace { Types = null! },
            new ProtodefProtocol(null!, new Dictionary<string, ProtodefNamespace>())
        ];

        foreach (var node in nodes)
            _ = ProtodefTypeStructuralComparer.Instance.GetHashCode(node);
    }

    private static (ProtodefType Left, ProtodefType Right) CreatePair(string kind) => kind switch
    {
        "primitive" => (TypeFactory.Parse("\"varint\""), TypeFactory.Parse("\"varint\"")),
        "number" => (TypeFactory.Parse("\"u8\""), TypeFactory.Parse("\"u8\"")),
        "custom" => (TypeFactory.Parse("\"custom_type\""), TypeFactory.Parse("\"custom_type\"")),
        "container" => (
            TypeFactory.Parse("""["container", [{"name": "a", "type": "varint"}]]"""),
            TypeFactory.Parse("""["container", [{"name": "a", "type": "varint"}]]""")),
        "bitfield" => (
            TypeFactory.Parse("""["bitfield", [{"name": "a", "size": 1, "signed": false}]]"""),
            TypeFactory.Parse("""["bitfield", [{"name": "a", "size": 1, "signed": false}]]""")),
        "bitflags" => (
            TypeFactory.Parse("""["bitflags", {"type": "u8", "flags": ["a", "b"]}]"""),
            TypeFactory.Parse("""["bitflags", {"type": "u8", "flags": ["a", "b"]}]""")),
        "buffer" => (
            TypeFactory.Parse("""["buffer", {"countType": "varint"}]"""),
            TypeFactory.Parse("""["buffer", {"countType": "varint"}]""")),
        "mapper" => (
            TypeFactory.Parse("""["mapper", {"type": "varint", "mappings": {"0": "zero"}}]"""),
            TypeFactory.Parse("""["mapper", {"type": "varint", "mappings": {"0": "zero"}}]""")),
        "array" => (
            TypeFactory.Parse("""["array", {"type": "u8", "count": 3}]"""),
            TypeFactory.Parse("""["array", {"type": "u8", "count": 3}]""")),
        "option" => (
            TypeFactory.Parse("""["option", "string"]"""),
            TypeFactory.Parse("""["option", "string"]""")),
        "pstring" => (
            TypeFactory.Parse("""["pstring", {"countType": "varint"}]"""),
            TypeFactory.Parse("""["pstring", {"countType": "varint"}]""")),
        "switch" => (
            TypeFactory.Parse("""["switch", {"compareTo": "x", "fields": {"1": "u8"}, "default": "string"}]"""),
            TypeFactory.Parse("""["switch", {"compareTo": "x", "fields": {"1": "u8"}, "default": "string"}]""")),
        "customSwitch" => (
            TypeFactory.Parse("""["cus_switch", {"compareTo": "x"}]"""),
            TypeFactory.Parse("""["cus_switch", {"compareTo": "x"}]""")),
        "topBitSetTerminatedArray" => (
            TypeFactory.Parse("""["topBitSetTerminatedArray", {"type": "varint"}]"""),
            TypeFactory.Parse("""["topBitSetTerminatedArray", {"type": "varint"}]""")),
        "registryEntryHolder" => (
            TypeFactory.Parse("""["registryEntryHolder", {"baseName": "b", "otherwise": {"name": "o", "type": "varint"}}]"""),
            TypeFactory.Parse("""["registryEntryHolder", {"baseName": "b", "otherwise": {"name": "o", "type": "varint"}}]""")),
        "registryEntryHolderSet" => (
            TypeFactory.Parse("""["registryEntryHolderSet", {"base": {"name": "b", "type": "varint"}, "otherwise": {"name": "o", "type": "varint"}}]"""),
            TypeFactory.Parse("""["registryEntryHolderSet", {"base": {"name": "b", "type": "varint"}, "otherwise": {"name": "o", "type": "varint"}}]""")),
        "loop" => (
            TypeFactory.Parse("""["loop", {"endVal": 5, "type": "u8"}]"""),
            TypeFactory.Parse("""["loop", {"endVal": 5, "type": "u8"}]""")),
        "namespace" => (CreateNamespace(), CreateNamespace()),
        "protocol" => (CreateProtocol(), CreateProtocol()),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    private static ProtodefNamespace CreateNamespace()
    {
        var ns = new ProtodefNamespace();
        ns.Types["value"] = new ProtodefVarInt();
        return ns;
    }

    private static ProtodefProtocol CreateProtocol() =>
        ProtodefProtocol.Deserialize("""{"types": {"a": "varint"}, "ns": {"types": {"b": "u8"}}}""");
}
