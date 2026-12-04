using Protodef.Comparers;

namespace Protodef;

public sealed class ProtodefContainerField
{
    public ProtodefContainerField(bool? anon, string? name, ProtodefType type)
    {
        Anon = anon;
        Name = name;
        Type = type ?? throw new ArgumentNullException(nameof(type));
    }

    public int? WireIndex { get; internal set; }

    public bool? Anon { get; }

    public string? Name { get; }

    public ProtodefType Type { get; set; }

    public bool IsAnon => Anon == true;

    public ProtodefContainerField Clone()
    {
        var clone = new ProtodefContainerField(Anon, Name, (ProtodefType)Type.Clone());
        clone.WireIndex = WireIndex;
        clone.Type.Parent = null; // или назначишь позже в OnDeserialized
        return clone;
    }

    public override bool Equals(object? obj)
    {
        return obj is ProtodefContainerField other && Equals(this, other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Anon, Name, ProtodefTypeStructuralComparer.Instance.GetHashCode(Type));
    }

    private static bool Equals(ProtodefContainerField? a, ProtodefContainerField? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null) return false;
        if (b is null) return false;

        return a.Anon == b.Anon
               && a.Name == b.Name
               && ProtodefTypeStructuralComparer.Instance.Equals(a.Type, b.Type);
    }
}
