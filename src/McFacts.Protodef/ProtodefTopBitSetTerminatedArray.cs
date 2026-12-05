namespace Protodef;

public sealed class ProtodefTopBitSetTerminatedArray : ProtodefType
{
    public required ProtodefType Type { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get { yield return new KeyValuePair<string?, ProtodefType>("type", Type); }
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
        return FinishClone(
            new ProtodefTopBitSetTerminatedArray { Type = (ProtodefType)Type.Clone() },
            this);
    }
}
