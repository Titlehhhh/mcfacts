using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

public class MapperChildTests
{
    private static ProtodefMapper ParseMapper()
    {
        return Assert.IsType<ProtodefMapper>(TypeFactory.Parse(
            """
            ["mapper", {
              "type": ["container", [{"name": "id", "type": "varint"}]],
              "mappings": {"0": "zero"}
            }]
            """));
    }

    [Fact]
    public void MapperTypeIsAChild()
    {
        var mapper = ParseMapper();

        var child = Assert.Single(mapper.Children);

        Assert.Equal("type", child.Key);
        Assert.Same(mapper.Type, child.Value);
    }

    [Fact]
    public void MapperChildReceivesParentAndName()
    {
        var mapper = ParseMapper();

        Assert.Same(mapper, mapper.Type.Parent);
        Assert.Equal("type", mapper.Type.ParentName);
    }

    [Fact]
    public void GetByPathFindsTheTypeInsideAMapper()
    {
        var mapper = ParseMapper();

        var found = mapper.GetByPath("type");

        Assert.Same(mapper.Type, found);
        Assert.IsType<ProtodefContainer>(found);
    }

    [Fact]
    public void MapperCloneKeepsTheChildLink()
    {
        var mapper = ParseMapper();

        var clone = Assert.IsType<ProtodefMapper>(mapper.Clone());

        Assert.Equal(mapper.ToJson(), clone.ToJson());
        Assert.Same(clone, clone.Type.Parent);
        Assert.Equal("type", clone.Type.ParentName);
        Assert.Equal("type", Assert.Single(clone.Children).Key);
    }
}
