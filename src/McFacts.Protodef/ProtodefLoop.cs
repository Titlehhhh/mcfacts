using System.Diagnostics.CodeAnalysis;

namespace Protodef;

public sealed class ProtodefLoop : ProtodefType
{
    public ProtodefLoop()
    {
    }

    [SetsRequiredMembers]
    private ProtodefLoop(ProtodefLoop other)
    {
        LoopName = other.LoopName;
        EndValue = other.EndValue;
        Type = (ProtodefType)other.Type.Clone();
    }

    public required string LoopName { get; set; }

    public uint EndValue { get; set; }

    public required ProtodefType Type
    {
        get;
        set => field = value ?? throw new ArgumentNullException("value");
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("type", Type);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        Type = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefLoop(this), this);
    }
}
