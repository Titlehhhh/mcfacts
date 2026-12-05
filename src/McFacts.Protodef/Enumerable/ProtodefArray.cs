namespace Protodef.Enumerable;

public sealed class ProtodefArray : ProtodefType
{
    public required ProtodefType Type { get; set; }

    public ProtodefType? CountType { get; set; }

    public object? Count { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("type", Type);
            if (CountType is not null)
                yield return new KeyValuePair<string?, ProtodefType>("countType", CountType);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        if (matchedKey == "countType")
            CountType = newChild;
        else
            Type = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        var owner = new ProtodefArray
        {
            Type = (ProtodefType)Type.Clone(),
            CountType = (ProtodefType?)CountType?.Clone(),
            Count = Count
        };

        return FinishClone(owner, this);
    }
}
