namespace Protodef.Primitive;

public sealed class ProtodefBool : ProtodefType
{
    public override string ToString()
    {
        return "bool";
    }

    public override string? GetClrType()
    {
        return "bool";
    }

    public override object Clone()
    {
        return new ProtodefBool();
    }
}