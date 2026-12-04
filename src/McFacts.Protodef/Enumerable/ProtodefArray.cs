namespace Protodef.Enumerable;

public sealed class ProtodefArray : ProtodefType
{
    public ProtodefType Type { get; set; }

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
        if (ReferenceEquals(CountType, oldChild) || key == "countType")
        {
            CountType = newChild;
            return true;
        }

        if (ReferenceEquals(Type, oldChild) || key == "type")
        {
            Type = newChild;
            return true;
        }

        return false;
    }

    public override string? GetClrType()
    {
        var netType = Type.GetClrType();
        if (netType is not null) return netType + "[]";
        return null;
    }

    public override object Clone()
    {
        var owner = new ProtodefArray
        {
            Type = (ProtodefType)Type.Clone(),
            CountType = CountType?.Clone() as ProtodefType,
            Count = Count
        };

        if (owner.CountType is not null) owner.CountType.Parent = owner;
        owner.Type.Parent = owner;
        return owner;
    }
}
