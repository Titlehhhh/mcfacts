namespace Protodef.Enumerable;

public sealed class ProtodefBuffer : ProtodefType
{
    public ProtodefType? CountType { get; set; }

    public object? Count { get; set; }

    public bool? Rest { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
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
        CountType = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        var owner = new ProtodefBuffer
        {
            CountType = (ProtodefType?)CountType?.Clone(),
            Count = Count,
            Rest = Rest
        };

        return FinishClone(owner, this);
    }
}
