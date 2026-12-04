using System.Text.Json;
using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

/// <summary>
/// An unknown ProtoDef type name must fail loudly. Guessing a construct from the payload shape
/// produces a plausible but wrong tree that only shows up much later in somebody else's schema.
/// </summary>
public class UnknownTypeTests
{
    private static JsonException DeserializeFails(string typeJson)
    {
        var json = $"{{\"types\":{{\"Mystery\":{typeJson}}}}}";
        return Assert.Throws<JsonException>(() => ProtodefProtocol.Deserialize(json, "protocol.json"));
    }

    [Fact]
    public void UnknownNameThrowsWithTypeNameAndSource()
    {
        var exception = DeserializeFails("""["mystery_construct", {"foo": 1}]""");

        var messages = exception.ToString();
        Assert.Contains("mystery_construct", messages);
        Assert.Contains("protocol.json", messages);
    }

    [Fact]
    public void ObjectWithTypeIsNotGuessedToBeALoop()
    {
        var exception = DeserializeFails("""["mystery_construct", {"type": "varint"}]""");

        Assert.Contains("mystery_construct", exception.ToString());
    }

    [Fact]
    public void ObjectWithCompareToIsNotGuessedToBeASwitch()
    {
        var exception = DeserializeFails("""["mystery_construct", {"compareTo": "type"}]""");

        Assert.Contains("mystery_construct", exception.ToString());
    }

    [Fact]
    public void LoopNameIsReadExplicitly()
    {
        var loop = Assert.IsType<ProtodefLoop>(TypeFactory.Parse("""["loop", {"endVal": 255, "type": "varint"}]"""));

        Assert.Equal("loop", loop.LoopName);
        Assert.Equal(255u, loop.EndValue);
    }

    [Fact]
    public void EntityMetadataLoopInstanceIsReadExplicitly()
    {
        var loop = Assert.IsType<ProtodefLoop>(
            TypeFactory.Parse("""["entityMetadataLoop", {"endVal": 255, "type": "u8"}]"""));

        Assert.Equal("entityMetadataLoop", loop.LoopName);
    }

    [Theory]
    [InlineData("cus_switch")]
    [InlineData("particleData")]
    [InlineData("entityMetadataItem")]
    public void ParameterizedSwitchInstanceIsReadExplicitly(string name)
    {
        var @switch = Assert.IsType<ProtodefCustomSwitch>(
            TypeFactory.Parse("[\"" + name + "\", {\"compareTo\": \"type\"}]"));

        Assert.Equal(name, @switch.Owner);
        Assert.Equal("type", @switch.CompareTo);
    }

    [Fact]
    public void ParameterizedSwitchInstanceRequiresOnlyCompareTo()
    {
        var exception = DeserializeFails("""["particleData", {"compareTo": "type", "extra": 1}]""");

        Assert.Contains("particleData", exception.ToString());
    }
}
