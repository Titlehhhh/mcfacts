using System.Text.Json.Nodes;
using McFacts.Protocol.Serialization;

namespace McFacts.Tests.Serialization;

/// <summary>
/// Pins the TOON shapes the encoder produces directly from a <see cref="JsonNode"/> tree: inline
/// scalars, list arrays, tabular arrays, nesting, quoting and the root forms.
/// </summary>
public class ToonSerializerTests
{
    private static string Encode(string json) => ToonSerializer.Encode(JsonNode.Parse(json));

    [Fact]
    public void ScalarsUseColonSpace()
    {
        Assert.Equal("a: 1\nb: x\nc: true\nd: null", Encode("""{"a":1,"b":"x","c":true,"d":null}"""));
    }

    [Fact]
    public void PrimitiveArrayIsInline()
    {
        Assert.Equal("v[2]: 1,2", Encode("""{"v":[1,2]}"""));
    }

    [Fact]
    public void ObjectArrayIsTabular()
    {
        Assert.Equal("l[2]{a}:\n  1\n  2", Encode("""{"l":[{"a":1},{"a":2}]}"""));
    }

    [Fact]
    public void NestedObjectsAreIndented()
    {
        Assert.Equal("o:\n  k: true", Encode("""{"o":{"k":true}}"""));
    }

    [Fact]
    public void ObjectListItemsUseDash()
    {
        Assert.Equal(
            "l[2]:\n  - a:\n      b: 1\n  - a:\n      b: 2",
            Encode("""{"l":[{"a":{"b":1}},{"a":{"b":2}}]}"""));
    }

    [Fact]
    public void StringsWithDelimitersAreQuoted()
    {
        Assert.Equal("s: \"a,b\"", Encode("""{"s":"a,b"}"""));
    }

    [Fact]
    public void EmptyArrayKeepsItsHeader()
    {
        Assert.Equal("e[0]:", Encode("""{"e":[]}"""));
    }

    [Fact]
    public void RootFormsAreHandled()
    {
        Assert.Equal("[2]: 1,2", Encode("[1,2]"));
        Assert.Equal("a: 1", Encode("""{"a":1}"""));
        Assert.Equal("null", ToonSerializer.Encode(null));
    }
}
