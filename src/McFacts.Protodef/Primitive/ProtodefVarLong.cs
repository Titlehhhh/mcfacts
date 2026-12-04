namespace Protodef.Primitive;

public sealed class ProtodefVarLong : ProtodefType
{
    public override string ToString()
    {
        return "varlong";
    }

    public override string? GetClrType()
    {
        return "long";
    }

    public override object Clone()
    {
        return new ProtodefVarLong();
    }
}