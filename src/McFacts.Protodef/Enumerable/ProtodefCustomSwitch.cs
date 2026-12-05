using System.Diagnostics.CodeAnalysis;

namespace Protodef.Enumerable;

public sealed class ProtodefCustomSwitch : ProtodefSwitch
{
    public string? Owner { get; set; }

    public ProtodefCustomSwitch()
    {
    }

    [SetsRequiredMembers]
    private ProtodefCustomSwitch(ProtodefCustomSwitch other) : base(other)
    {
        Owner = other.Owner;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefCustomSwitch(this), this);
    }
}
