using Protodef;
using Protodef.Comparers;
using Protodef.Enumerable;

namespace McFacts.Tests;

public class ContainerWireIndexTests
{
    private static ProtodefContainerField Field(string name) =>
        new(null, name, new Protodef.Primitive.ProtodefVarInt());

    [Fact]
    public void WireIndexFollowsInsertion()
    {
        var container = new ProtodefContainer([Field("a"), Field("b")]);

        container.AddField(Field("c"));

        Assert.Equal(new int?[] { 0, 1, 2 }, container.Fields.Select(f => f.WireIndex));
        Assert.Equal(3, container.Fields.Count);
    }

    [Fact]
    public void WireIndexFollowsRemoval()
    {
        var container = new ProtodefContainer([Field("a"), Field("b"), Field("c")]);

        Assert.True(container.RemoveField(container.Fields[0]));

        Assert.Equal(new int?[] { 0, 1 }, container.Fields.Select(f => f.WireIndex));
        Assert.Equal(new[] { "b", "c" }, container.Fields.Select(f => f.Name));
    }

    [Fact]
    public void WireIndexFollowsInsertAtPosition()
    {
        var container = new ProtodefContainer([Field("a"), Field("c")]);

        container.InsertField(1, Field("b"));

        Assert.Equal(new[] { "a", "b", "c" }, container.Fields.Select(f => f.Name));
        Assert.Equal(new int?[] { 0, 1, 2 }, container.Fields.Select(f => f.WireIndex));
    }

    [Fact]
    public void ContainersWithDifferentWireIndexesAreNotEqual()
    {
        var left = new ProtodefContainer([Field("a"), Field("b")]);
        var right = new ProtodefContainer([Field("a"), Field("b")]);
        right.Fields[0].WireIndex = 1;
        right.Fields[1].WireIndex = 0;

        var comparer = ProtodefTypeStructuralComparer.Instance;

        Assert.False(comparer.Equals(left, right));
        Assert.False(comparer.Equals(right, left));
    }

    [Fact]
    public void ContainerFieldEqualityIncludesWireIndex()
    {
        var left = new ProtodefContainerField(null, "a", new Protodef.Primitive.ProtodefVarInt()) { WireIndex = 0 };
        var right = new ProtodefContainerField(null, "a", new Protodef.Primitive.ProtodefVarInt()) { WireIndex = 0 };

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());

        right.WireIndex = 1;

        Assert.NotEqual(left, right);
    }
}
