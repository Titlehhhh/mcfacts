namespace Protodef;

public sealed class ProtodefPrefixedString : ProtodefType
{
    public ProtodefPrefixedString(ProtodefType countType)
    {
        ArgumentNullException.ThrowIfNull(countType);
        CountType = countType;
    }

    public ProtodefType CountType { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("countType", CountType);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        CountType = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefPrefixedString((ProtodefType)CountType.Clone()), this);
    }

    public override string ToString() => "pstring";
}
