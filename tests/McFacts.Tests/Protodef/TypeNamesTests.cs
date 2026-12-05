using Protodef;
using Protodef.Converters;
using Protodef.Primitive;

namespace McFacts.Tests;

public class TypeNamesTests
{
    [Theory]
    [InlineData("i8")]
    [InlineData("u8")]
    [InlineData("i16")]
    [InlineData("u16")]
    [InlineData("li16")]
    [InlineData("lu16")]
    [InlineData("i32")]
    [InlineData("u32")]
    [InlineData("li32")]
    [InlineData("lu32")]
    [InlineData("i64")]
    [InlineData("u64")]
    [InlineData("li64")]
    [InlineData("lu64")]
    [InlineData("f32")]
    [InlineData("lf32")]
    [InlineData("f64")]
    [InlineData("lf64")]
    public void NumberNameReadsBackAsTheSameName(string name)
    {
        var type = TypeFactory.Parse($"\"{name}\"");

        var numeric = Assert.IsType<ProtodefNumericType>(type);
        Assert.Equal(name, numeric.ProtodefName);
        Assert.Equal(name, ProtodefTypeAnalyzer.GetKindName(type));
    }

    [Fact]
    public void EveryPrimitiveNameReadsBackAsItself()
    {
        foreach (var name in new[] { "varint", "varlong", "void", "string", "bool" })
        {
            var type = TypeFactory.Parse($"\"{name}\"");

            Assert.Equal(name, ProtodefTypeAnalyzer.GetKindName(type));
            Assert.False(type is ProtodefCustomType);
        }
    }

    [Fact]
    public void RegistryHasNoDuplicateNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var numeric in ProtodefTypeNames.Numbers)
            Assert.True(names.Add(numeric.Name), $"duplicate name {numeric.Name}");

        foreach (var name in new[] { "container", "bitfield", "bitflags", "buffer", "mapper", "array", "option", "pstring", "switch", "topBitSetTerminatedArray", "registryEntryHolder", "registryEntryHolderSet", "varint", "varlong", "void", "string", "bool" })
        {
            Assert.True(ProtodefTypeNames.TryGet(name, out var entry), $"missing entry {name}");
            Assert.Equal(name, entry.Name);
        }
    }
}
