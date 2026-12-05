namespace Protodef.Enumerable;

public class ProtodefRegistryEntryHolder : ProtodefType
{
    public required string BaseName { get; set; }

    public required ProtodefContainerField Otherwise { get; set; }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("otherwise", Otherwise.Type);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        Otherwise.Type = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(
            new ProtodefRegistryEntryHolder
            {
                BaseName = BaseName,
                Otherwise = Otherwise.Clone()
            },
            this);
    }
}
