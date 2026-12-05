namespace Protodef.Primitive;

public sealed class ProtodefVarInt : ProtodefType
{
    public override string ToString()
    {
        return "varint";
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefVarInt(), this);
    }
}