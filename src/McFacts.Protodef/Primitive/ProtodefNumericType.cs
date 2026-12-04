namespace Protodef.Primitive;

public sealed class ProtodefNumericType : ProtodefType
{
    public ProtodefNumericType(string name, string protodefName, bool signed, ByteOrder order)
    {
        NetName = name;
        ProtodefName = protodefName;
        Signed = signed;
        Order = order;
    }

    public string NetName { get; }

    public string ProtodefName { get; }

    public bool Signed { get; }

    public ByteOrder Order { get; }

    public override string ToString()
    {
        return ProtodefName;
    }

    public override string? GetClrType()
    {
        return NetName;
    }

    public override object Clone()
    {
        return new ProtodefNumericType(NetName, ProtodefName, Signed, Order);
    }
}
