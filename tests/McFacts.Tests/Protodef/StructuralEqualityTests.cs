using Protodef;
using Protodef.Comparers;
using Protodef.Enumerable;

namespace McFacts.Tests;

/// <summary>
/// Type nodes are identities: <see cref="ProtodefType.Equals(object)"/> is reference equality.
/// Code that needs "same shape" has to say so through
/// <see cref="ProtodefTypeStructuralComparer"/>.
/// </summary>
public class StructuralEqualityTests
{
    private static ProtodefType Build() =>
        TypeFactory.Parse(
            """
            ["container", [
              {"name": "a", "type": "varint"},
              {"name": "b", "type": ["switch", {"compareTo": "a", "fields": {"1": "u8"}, "default": "string"}]},
              {"anon": true, "type": ["array", {"type": "u8", "count": 3}]}
            ]]
            """);

    [Fact]
    public void StructurallyEqualTypesAreNotEqualByDefault()
    {
        var first = Build();
        var second = Build();

        Assert.NotSame(first, second);
        Assert.False(first.Equals(second));
        Assert.False(first == second);
    }

    [Fact]
    public void StructuralComparerTreatsEqualShapesAsEqual()
    {
        var first = Build();
        var second = Build();

        Assert.True(ProtodefTypeStructuralComparer.Instance.Equals(first, second));
        Assert.Equal(
            ProtodefTypeStructuralComparer.Instance.GetHashCode(first),
            ProtodefTypeStructuralComparer.Instance.GetHashCode(second));
    }

    [Fact]
    public void StructuralComparerSeesDifferences()
    {
        var first = Build();
        var different = TypeFactory.Parse("""["container", [{"name": "a", "type": "u8"}]]""");

        Assert.False(ProtodefTypeStructuralComparer.Instance.Equals(first, different));
    }

    [Fact]
    public void NullVersusEmptySwitchFieldsAreDifferentDiscoveries()
    {
        var withNull = (ProtodefSwitch)TypeFactory.Parse("""["switch", {"compareTo": "x"}]""");
        var withEmpty = (ProtodefSwitch)TypeFactory.Parse("""["switch", {"compareTo": "x", "fields": {}}]""");

        Assert.False(ProtodefTypeStructuralComparer.Instance.Equals(withNull, withEmpty));
    }
}
