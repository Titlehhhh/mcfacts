namespace Protodef.Enumerable;

public sealed class ProtodefBuffer : ProtodefType
{
    public ProtodefType? CountType { get; set; }

    public object? Count { get; set; }

    public bool? Rest { get; set; }

    public override string? GetClrType()
    {
        return "byte[]";
    }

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
        base.TryReplaceChild(key, oldChild, newChild);
        if (ReferenceEquals(CountType, oldChild) || key == "countType")
        {
            CountType = newChild;
            return true;
        }

        return false;
    }

    public override object Clone()
    {
        var owner = new ProtodefBuffer
        {
            CountType = (ProtodefType?)CountType?.Clone(),
            Count = Count,
            Rest = Rest
        };
        if (owner.CountType is not null) owner.CountType.Parent = owner;
        return owner;
    }
}
