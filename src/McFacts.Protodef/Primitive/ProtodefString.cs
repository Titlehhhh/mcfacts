namespace Protodef.Primitive;

public sealed class ProtodefString : ProtodefType
{
    public override string ToString()
    {
        return "string";
    }

    public override string? GetClrType()
    {
        return "string";
    }

    public override object Clone()
    {
        return new ProtodefString();
    }
}