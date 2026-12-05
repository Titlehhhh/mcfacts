using Protodef.Comparers;

namespace Protodef;

public sealed class ProtodefContainerField : IEquatable<ProtodefContainerField>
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

    public ProtodefType Type { get; internal set; }

    public bool IsAnon => Anon == true;

    public ProtodefContainerField Clone()
    {
        var clone = new ProtodefContainerField(Anon, Name, (ProtodefType)Type.Clone());
        clone.WireIndex = WireIndex;
        return clone;
    }

    public bool Equals(ProtodefContainerField? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;
        return WireIndex == other.WireIndex
            && Anon == other.Anon
            && Name == other.Name
            && ProtodefTypeStructuralComparer.Instance.Equals(Type, other.Type);
    }

    public override bool Equals(object? obj) => Equals(obj as ProtodefContainerField);

    public override int GetHashCode()
    {
        var typeHash = Type is null ? 0 : ProtodefTypeStructuralComparer.Instance.GetHashCode(Type);
        return HashCode.Combine(WireIndex, Anon, Name, typeHash);
    }
}
