using Protodef;

namespace McFacts.Tests;

/// <summary>
/// A clone has to carry every field: the clone is what the graph, usage and RAG walkers inspect,
/// and a lost field silently changes the JSON they emit.
/// </summary>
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
}
