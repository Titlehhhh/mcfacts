using System.Text.Json.Nodes;

namespace McFacts.Tests;

/// <summary>
/// <see cref="ProtodefType.ToJsonNode"/> is the public door the protocol layer uses to embed a
/// schema in a larger payload; it must describe the same tree as <see cref="ProtodefType.ToJson"/>.
/// </summary>
public class ToJsonNodeTests
{
    [Theory]
    [InlineData("""["container",[{"name":"id","type":"varint"},{"name":"sub","type":["option",["container",[{"name":"x","type":"u8"}]]]}]]""")]
    [InlineData("""["switch",{"compareTo":"id","fields":{"1":"varint","2":"string"}}]""")]
    [InlineData("""["array",{"countType":"varint","type":"string"}]""")]
    [InlineData("\"varint\"")]
    public void NodeMatchesTheTextWriter(string typeJson)
    {
        var type = TypeFactory.Parse(typeJson);

        var text = JsonNode.Parse(type.ToJson());
        var node = type.ToJsonNode();

        Assert.True(JsonNode.DeepEquals(text, node));
    }

    [Fact]
    public void NullTypeHasNoNode()
    {
        Assert.Null(((Protodef.ProtodefType?)null)?.ToJsonNode());
    }
}
