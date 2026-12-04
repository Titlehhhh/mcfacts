namespace Protodef.Primitive;

public sealed class ProtodefVarInt : ProtodefType
{
    public override string ToString()
    {
        return "varint";
    }

    public override string? GetClrType()
    {
        return "int";
    }

    public override object Clone()
    {
        return new ProtodefVarInt();
    }
}