namespace Protodef.Enumerable;

public class ProtodefRegistryEntryHolderSet : ProtodefType
{
    public required ProtodefContainerField Base { get; set; }

    public required ProtodefContainerField Otherwise { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("base", Base.Type);
            yield return new KeyValuePair<string?, ProtodefType>("otherwise", Otherwise.Type);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        if (matchedKey == "base")
            Base.Type = newChild;
        else
            Otherwise.Type = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(
            new ProtodefRegistryEntryHolderSet
            {
                Base = Base.Clone(),
                Otherwise = Otherwise.Clone()
            },
            this);
    }
}
