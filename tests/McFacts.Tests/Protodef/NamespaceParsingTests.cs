using Protodef;

namespace McFacts.Tests;

public class NamespaceParsingTests
{
    private const string ProtocolJson = """
        {
          "play": {
            "types": { "my_u8": "u8" },
            "toClient": {
              "types": {
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": "string" }
                  ]
                ]
              }
            }
          }
        }
        """;

    [Fact]
    public void NestedNamespaceAfterTypesIsRead()
    {
        var protocol = ProtodefProtocol.Deserialize(ProtocolJson);

        var play = protocol.Namespaces["play"];

        Assert.Contains("toClient", play.Types.Keys);
        Assert.True(play.Types.TryGetValue("my_u8", out _));
    }

    [Fact]
    public void TypesAfterNestedNamespaceAreRead()
    {
        var protocol = ProtodefProtocol.Deserialize(ProtocolJson);

        var toClient = (ProtodefNamespace)protocol.Namespaces["play"].Types["toClient"];

        Assert.Contains("packet", toClient.Types.Keys);
    }

    [Fact]
    public void NamespacesAreEnumeratedAfterTypes()
    {
        var protocol = ProtodefProtocol.Deserialize(ProtocolJson);

        var namespaces = protocol.EnumerateNamespaces().Select(ns => ns.Fullname).ToArray();

        Assert.Contains("play.toClient", namespaces);
        Assert.Contains("play", namespaces);
    }

    [Fact]
    public void NestedNamespacesBeforeAndAfterTypesAreBothKept()
    {
        var protocol = ProtodefProtocol.Deserialize(
            """
            {
              "play": {
                "sub": { "types": { "before": "u8" } },
                "types": { "own": "varint" },
                "other": { "types": { "after": "i32" } }
              }
            }
            """);

        var play = protocol.Namespaces["play"];

        Assert.Contains("sub", play.Types.Keys);
        Assert.Contains("own", play.Types.Keys);
        Assert.Contains("other", play.Types.Keys);
        Assert.True(((ProtodefNamespace)play.Types["sub"]).Types.ContainsKey("before"));
        Assert.True(((ProtodefNamespace)play.Types["other"]).Types.ContainsKey("after"));
    }
}
