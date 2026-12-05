using System.Linq;
using System.Text.Json.Nodes;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;

namespace McFacts.Tests;

public class SchemaAliasTests
{
    [Fact]
    public void PartialRangesKeepTheirInnerEndpoint()
    {
        var obj = new JsonObject
        {
            ["1-10"] = "a",
            ["11"] = "b",
            ["1"] = "c"
        };

        ProtocolSchemaSerializer.ApplyVersionAliases(obj, new ProtocolRange(1, 11));

        Assert.Equal(["first-10", "last", "first"], obj.Select(pair => pair.Key).ToArray());
    }

    [Fact]
    public void FullSupportedRangeBecomesFirstLast()
    {
        var obj = new JsonObject { ["1-11"] = "a" };

        ProtocolSchemaSerializer.ApplyVersionAliases(obj, new ProtocolRange(1, 11));

        Assert.Equal(["first-last"], obj.Select(pair => pair.Key).ToArray());
    }

    [Fact]
    public void KeysThatAreNotRangesAreUntouched()
    {
        var obj = new JsonObject
        {
            ["custom"] = "a",
            ["1-2-3"] = "b",
            ["v1"] = "c"
        };

        ProtocolSchemaSerializer.ApplyVersionAliases(obj, new ProtocolRange(1, 11));

        Assert.Equal(["custom", "1-2-3", "v1"], obj.Select(pair => pair.Key).ToArray());
    }

    [Fact]
    public void SingleVersionInsideTheRangeIsUntouched()
    {
        var obj = new JsonObject { ["5"] = "a" };

        ProtocolSchemaSerializer.ApplyVersionAliases(obj, new ProtocolRange(1, 11));

        Assert.Equal(["5"], obj.Select(pair => pair.Key).ToArray());
    }

    [Fact]
    public void ExistingSupportedRangeAliasesArePreserved()
    {
        var obj = new JsonObject
        {
            ["735-764"] = "a",
            ["765-769"] = "b",
            ["776-777"] = "c"
        };

        ProtocolSchemaSerializer.ApplyVersionAliases(obj, new ProtocolRange(735, 777));

        Assert.Equal(["first-764", "765-769", "776-last"], obj.Select(pair => pair.Key).ToArray());
    }
}
