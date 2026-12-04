namespace Protodef;

public sealed class ProtodefBitFieldNode : ICloneable
{
    public string Name { get; set; }

    public int Size { get; set; }

    public bool Signed { get; set; }

    public object Clone()
    {
        return new ProtodefBitFieldNode
        {
            Name = Name,
            Size = Size,
            Signed = Signed
        };
    }

    public override string ToString()
    {
        return $"name: {Name} size: {Size} signed: {Signed}";
    }
    
    public override bool Equals(object? obj)
    {
        if (obj is not ProtodefBitFieldNode other)
        {
            return false;
        }

        return Name == other.Name && Size == other.Size && Signed == other.Signed;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Name, Size, Signed);
    }
}