using Protodef;
using Protodef.Converters;
using Protodef.Primitive;

namespace McFacts.Tests;

/// <summary>
/// The ProtoDef type names live in one registry (<see cref="ProtodefTypeNames"/>). Every
/// fixed-width number must read back as the same name and map to the CLR type a consumer
/// expects; a mismatch (the old <c>u32</c> → <c>"unit"</c> typo) is silently wrong data.
/// </summary>
public class TypeNamesTests
{
    [Theory]
    [InlineData("i8", "sbyte")]
    [InlineData("u8", "byte")]
    [InlineData("i16", "short")]
    [InlineData("u16", "ushort")]
    [InlineData("li16", "short")]
    [InlineData("lu16", "ushort")]
    [InlineData("i32", "int")]
    [InlineData("u32", "uint")]
    [InlineData("li32", "int")]
    [InlineData("lu32", "uint")]
    [InlineData("i64", "long")]
    [InlineData("u64", "ulong")]
    [InlineData("li64", "long")]
    [InlineData("lu64", "ulong")]
    [InlineData("f32", "float")]
    [InlineData("lf32", "float")]
    [InlineData("f64", "double")]
    [InlineData("lf64", "double")]
    public void NumberNameReadsBackAsTheSameNameAndClrType(string name, string expectedClr)
    {
        var type = TypeFactory.Parse($"\"{name}\"");

        var numeric = Assert.IsType<ProtodefNumericType>(type);
        Assert.Equal(name, numeric.ProtodefName);
        Assert.Equal(expectedClr, numeric.GetClrType());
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
