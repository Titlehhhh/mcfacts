namespace Protodef;

public sealed class ProtodefPrefixedString : ProtodefType
{
    public ProtodefPrefixedString(ProtodefType countType)
    {
        ArgumentNullException.ThrowIfNull(countType);
        CountType = countType;
    }

    public ProtodefType CountType { get; set; }

    public override string? GetClrType()
    {
        return "string";
    }

    public override object Clone()
    {
        var owner = new ProtodefPrefixedString((ProtodefType)CountType.Clone());
        owner.CountType.Parent = owner;
        return owner;
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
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

    public override string ToString() => "pstring";
}
