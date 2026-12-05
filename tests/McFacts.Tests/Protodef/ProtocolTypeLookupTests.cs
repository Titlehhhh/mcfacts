using Protodef;

namespace McFacts.Tests;

public class ProtocolTypeLookupTests
{
    private static ProtodefProtocol Parse()
    {
        return ProtodefProtocol.Deserialize(
            """
            {
              "types": { "root": "u8" },
              "play": {
                "toClient": {
                  "types": {
                    "teams": ["container", [{"name": "name", "type": "string"}]]
                  }
                }
              }
            }
            """);
    }

    [Fact]
    public void TryFindTypeRejectsNullValues()
    {
        var protocol = Parse();
        protocol.Types["ghost"] = null!;

        Assert.False(protocol.TryFindType("ghost", out var type));
        Assert.Null(type);
    }

    [Fact]
    public void FindTypeThrowsForNullValuesWithTheName()
    {
        var protocol = Parse();
        protocol.Types["ghost"] = null!;

        var exception = Assert.Throws<KeyNotFoundException>(() => protocol.FindType("ghost"));

        Assert.Contains("ghost", exception.Message);
    }

    [Fact]
    public void IndexerResolvesAConcreteTypePath()
    {
        var protocol = Parse();

        var type = protocol["play.toClient.teams"];

        Assert.NotNull(type);
        Assert.IsType<Protodef.Enumerable.ProtodefContainer>(type);
    }

    [Fact]
    public void IndexerReturnsNullForMissingPaths()
    {
        var protocol = Parse();

        Assert.Null(protocol["play.toClient.missing"]);
        Assert.Null(protocol["play.missing.teams"]);
        Assert.Null(protocol["missing"]);
        Assert.Null(protocol[""]);
    }

    [Fact]
    public void IndexerDoesNotCastAConcreteTypeToNamespace()
    {
        var protocol = Parse();

        Assert.Null(protocol["play.toClient.teams.name"]);
    }
}
