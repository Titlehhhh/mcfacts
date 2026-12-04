namespace Protodef.Enumerable;

public class ProtodefRegistryEntryHolderSet : ProtodefType
{
    public ProtodefContainerField Base { get; set; }

    public ProtodefContainerField Otherwise { get; set; } 
    
    public override object Clone()
    {
        return new ProtodefRegistryEntryHolderSet
        {
            Base = (ProtodefContainerField)Base.Clone(),
            Otherwise = (ProtodefContainerField)Otherwise.Clone()
        };
    }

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
        base.TryReplaceChild(key, oldChild, newChild);
        if (ReferenceEquals(Base.Type, oldChild) || key == "base")
        {
            Base.Type = newChild;
            return true;
        }

        if (ReferenceEquals(Otherwise.Type, oldChild) || key == "otherwise")
        {
            Otherwise.Type = newChild;
            return true;
        }

        return false;
    }
}
