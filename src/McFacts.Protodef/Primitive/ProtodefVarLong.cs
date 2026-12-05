namespace Protodef.Primitive;

public sealed class ProtodefVarLong : ProtodefType
{
    public override string ToString()
    {
        return "varlong";
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefVarLong(), this);
    }
}