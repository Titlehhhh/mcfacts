namespace Protodef.Primitive;

public sealed class ProtodefVoid : ProtodefType
{
    public override string ToString()
    {
        return "void";
    }

    public override string? GetClrType()
    {
        return "void";
    }

    public override object Clone()
    {
        return new ProtodefVoid();
    }
}