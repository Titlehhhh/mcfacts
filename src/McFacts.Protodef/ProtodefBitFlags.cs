namespace Protodef;

public sealed class ProtodefBitFlags : ProtodefType
{
    public string Type { get; set; }

    public object[] Flags { get; }

    public bool Big { get; set; }

    public int Shift { get; set; }

    public ProtodefBitFlags(string type, object[] flags, bool big = false, int shift = 0)
    {
        Type = type;
        Flags = (object[])flags.Clone();
        Big = big;
        Shift = shift;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefBitFlags(Type, Flags, Big, Shift), this);
    }
}