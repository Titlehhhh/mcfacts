namespace Protodef;

public sealed class ProtodefBitFieldNode : ICloneable, IEquatable<ProtodefBitFieldNode>
{
    public string Name { get; internal set; } = string.Empty;

    public int Size { get; internal set; }

    public bool Signed { get; internal set; }

    public object Clone()
    {
        return new ProtodefBitFieldNode
        {
            Name = Name,
            Size = Size,
            Signed = Signed
        };
    }

    public bool Equals(ProtodefBitFieldNode? other) =>
        other is not null && Name == other.Name && Size == other.Size && Signed == other.Signed;

    public override bool Equals(object? obj) => Equals(obj as ProtodefBitFieldNode);

    public override int GetHashCode() => HashCode.Combine(Name, Size, Signed);

    public override string ToString()
    {
        return $"name: {Name} size: {Size} signed: {Signed}";
    }
}
