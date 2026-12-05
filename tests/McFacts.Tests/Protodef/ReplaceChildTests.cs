using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

public class ReplaceChildTests
{
    private static ProtodefType StructurallyEqualContainer()
    {
        return TypeFactory.Parse("""["container", [{"name": "v", "type": "varint"}]]""");
    }

    [Fact]
    public void ContainerReplacesTheExactInstanceWhenSiblingsAreStructurallyEqual()
    {
        var first = StructurallyEqualContainer();
        var second = StructurallyEqualContainer();
        Assert.Equal(first.ToJson(), second.ToJson());

        var parent = TypeFactory.Container(("a", first), ("b", second));
        var replacement = TypeFactory.Parse("""["container", [{"name": "w", "type": "u8"}]]""");

        Assert.True(parent.TryReplaceChild("missing", second, replacement));

        Assert.Same(first, parent.Fields[0].Type);
        Assert.Same(replacement, parent.Fields[1].Type);
    }

    [Fact]
    public void ContainerDoesNotReplaceAStructurallyEqualButDifferentChild()
    {
        var child = StructurallyEqualContainer();
        var lookalike = StructurallyEqualContainer();
        var parent = TypeFactory.Container(("a", child));

        var replacement = TypeFactory.Parse("""["container", []]""");

        Assert.False(parent.TryReplaceChild("missing", lookalike, replacement));
        Assert.Same(child, parent.Fields[0].Type);
    }

    [Fact]
    public void SwitchReplacesTheExactInstanceWhenCasesAreStructurallyEqual()
    {
        var first = StructurallyEqualContainer();
        var second = StructurallyEqualContainer();
        var sw = (ProtodefSwitch)TypeFactory.Parse(
            """["switch", {"compareTo": "x", "fields": {"one": "varint", "two": "u8"}}]""");
        sw.Fields!["one"] = first;
        sw.Fields["two"] = second;

        var replacement = TypeFactory.Parse("""["container", []]""");

        Assert.True(sw.TryReplaceChild("missing", second, replacement));

        Assert.Same(first, sw.Fields["one"]);
        Assert.Same(replacement, sw.Fields["two"]);
    }

    [Fact]
    public void ContainerDoesNotReplaceByKeyWhenTheOldChildIsNotAChild()
    {
        var child = StructurallyEqualContainer();
        var parent = TypeFactory.Container(("a", child));
        var foreign = StructurallyEqualContainer();
        var replacement = TypeFactory.Parse("""["container", []]""");

        Assert.False(parent.TryReplaceChild("a", foreign, replacement));
        Assert.Same(child, parent.Fields[0].Type);
    }

    [Fact]
    public void SwitchDoesNotReplaceByKeyWhenTheOldChildIsNotAChild()
    {
        var field = StructurallyEqualContainer();
        var @default = StructurallyEqualContainer();
        var sw = (ProtodefSwitch)TypeFactory.Parse(
            """["switch", {"compareTo": "x", "fields": {"a": "varint"}, "default": "u8"}]""");
        sw.Fields!["a"] = field;
        sw.Default = @default;
        var foreign = StructurallyEqualContainer();
        var replacement = TypeFactory.Parse("""["container", []]""");

        Assert.False(sw.TryReplaceChild("default", foreign, replacement));
        Assert.False(sw.TryReplaceChild("a", foreign, replacement));
        Assert.Same(field, sw.Fields["a"]);
        Assert.Same(@default, sw.Default);
    }

    [Fact]
    public void ReplacementAdoptsTheNewChildAndDetachesTheOldOne()
    {
        var child = StructurallyEqualContainer();
        var parent = TypeFactory.Container(("a", child));
        var replacement = TypeFactory.Parse("""["container", []]""");

        Assert.True(parent.TryReplaceChild("a", child, replacement));

        Assert.Same(parent, replacement.Parent);
        Assert.Equal("a", replacement.ParentName);
        Assert.Null(child.Parent);
        Assert.Null(child.ParentName);
    }

    [Fact]
    public void EqualityOperatorNoLongerComparesStructure()
    {
        var a = StructurallyEqualContainer();
        var b = StructurallyEqualContainer();

        Assert.False(a == b);
        Assert.True(a != b);

        ProtodefType same = a;
        Assert.True(same == a);
    }
}
