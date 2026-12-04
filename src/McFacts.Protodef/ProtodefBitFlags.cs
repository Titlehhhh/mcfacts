namespace Protodef;

public sealed class ProtodefBitFlags : ProtodefType
{
    public string Type { get; set; }

    public object[] Flags { get; set; }

    public bool Big { get; set; }

    public int Shift { get; set; }

    public ProtodefBitFlags(string type, object[] flags, bool big = false, int shift = 0)
    {
        Type = type;
        Flags = flags;
        Big = big;
        Shift = shift;
    }

    public override object Clone()
    {
        return new ProtodefBitFlags(Type, Flags, Big, Shift);
    }
}