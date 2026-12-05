namespace Protodef.Primitive;

public sealed class ProtodefBool : ProtodefType
{
    public override string ToString()
    {
        return "bool";
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefBool(), this);
    }
}