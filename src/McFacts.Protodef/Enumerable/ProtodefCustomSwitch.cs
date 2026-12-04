namespace Protodef.Enumerable;

public sealed class ProtodefCustomSwitch : ProtodefSwitch
{
    public string? Owner { get; set; }

    public ProtodefCustomSwitch()
    {
    }

    private ProtodefCustomSwitch(ProtodefCustomSwitch other) : base(other)
    {
        Owner = other.Owner;
    }

    public override object Clone()
    {
        return new ProtodefCustomSwitch(this);
    }
}
