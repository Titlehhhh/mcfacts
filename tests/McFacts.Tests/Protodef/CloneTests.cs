using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

public class CloneTests
{
    [Fact]
    public void SwitchCloneKeepsCompareTo()
    {
        var original = TypeFactory.Parse(
            """
            ["switch", {"compareTo": "mode", "compareToValue": "alpha", "fields": {"a": "varint", "b": "u8"}, "default": "string"}]
            """);

        var clone = (ProtodefType)original.Clone();

        Assert.Equal(original.ToJson(), clone.ToJson());
    }

    [Fact]
    public void CustomSwitchCloneKeepsCompareToAndOwner()
    {
        var original = TypeFactory.Parse("""["cus_switch", {"compareTo": "type"}]""");

        var clone = (ProtodefType)original.Clone();

        Assert.Equal(original.ToJson(), clone.ToJson());
    }

    [Fact]
    public void LoopCloneKeepsLoopName()
    {
        var original = TypeFactory.Parse("""["loop", {"endVal": 255, "type": "varint"}]""");

        var clone = (ProtodefType)original.Clone();

        Assert.Equal(original.ToJson(), clone.ToJson());
    }

    [Fact]
    public void NestedCloneKeepsEverything()
    {
        var original = TypeFactory.Parse(
            """
            ["container", [
              {"name": "a", "type": ["switch", {"compareTo": "x", "fields": {"1": "varint"}}]},
              {"name": "b", "type": ["loop", {"endVal": 3, "type": "u8"}]}
            ]]
            """);

        var clone = (ProtodefType)original.Clone();

        Assert.Equal(original.ToJson(), clone.ToJson());
    }

    [Fact]
    public void CloneKeepsThePathOfTheOriginal()
    {
        var original = TypeFactory.Parse("""["container", [{"name": "a", "type": "varint"}]]""");

        Assert.False(string.IsNullOrEmpty(original.Path));

        var clone = (ProtodefType)original.Clone();

        Assert.Equal(original.Path, clone.Path);
    }

    [Fact]
    public void FixParentsRecursiveRestoresNamesAsWellAsParents()
    {
        var original = TypeFactory.Parse("""["container", [{"name": "a", "type": "varint"}]]""");

        var copy = original.CreatePrimitiveResolvedCopy();

        var container = Assert.IsType<Protodef.Enumerable.ProtodefContainer>(copy);
        var child = Assert.Single(container.Fields).Type;
        Assert.Same(container, child.Parent);
        Assert.Equal("a", child.ParentName);
        Assert.EndsWith("a", child.Path);
    }

    [Fact]
    public void BitFlagsCloneDoesNotShareTheFlagsArray()
    {
        var original = (ProtodefBitFlags)TypeFactory.Parse(
            """["bitflags", {"type": "u8", "flags": ["a", "b"]}]""");

        var clone = (ProtodefBitFlags)original.Clone();
        clone.Flags[0] = "z";

        Assert.NotSame(original.Flags, clone.Flags);
        Assert.Equal("a", original.Flags[0]);
    }

    [Fact]
    public void BitFieldDoesNotShareTheCallerList()
    {
        var nodes = new List<ProtodefBitFieldNode>
        {
            new() { Name = "a", Size = 1, Signed = false }
        };

        var bitField = new ProtodefBitField(nodes);
        var clone = (ProtodefBitField)bitField.Clone();
        nodes.Add(new ProtodefBitFieldNode { Name = "b", Size = 1, Signed = false });

        Assert.Single(bitField);
        Assert.NotSame(bitField.First(), clone.First());
    }

    [Fact]
    public void MapperCloneDoesNotShareMappings()
    {
        var original = (ProtodefMapper)TypeFactory.Parse(
            """["mapper", {"type": "varint", "mappings": {"0": "zero"}}]""");

        var clone = (ProtodefMapper)original.Clone();
        clone.Mappings["1"] = "one";

        Assert.NotSame(original.Mappings, clone.Mappings);
        Assert.False(original.Mappings.ContainsKey("1"));
    }

    [Fact]
    public void ContainerCloneDoesNotShareFields()
    {
        var original = (ProtodefContainer)TypeFactory.Parse(
            """["container", [{"name": "a", "type": "varint"}]]""");

        var clone = (ProtodefContainer)original.Clone();

        Assert.NotSame(original.Fields[0], clone.Fields[0]);
        Assert.NotSame(original.Fields[0].Type, clone.Fields[0].Type);
    }
}
