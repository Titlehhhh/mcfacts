namespace Protodef.Enumerable;

public class ProtodefRegistryEntryHolder : ProtodefType
{
    public string BaseName { get; set; }

    public ProtodefContainerField Otherwise { get; set; } 
    public override object Clone()
    {
        var newObj = new ProtodefRegistryEntryHolder
        {
            BaseName = BaseName,
            Otherwise = (ProtodefContainerField)Otherwise.Clone()
        };
        return newObj;
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("otherwise", Otherwise.Type);
        }
    }
    
    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        base.TryReplaceChild(key, oldChild, newChild);
        if (ReferenceEquals(Otherwise.Type, oldChild) || key == "otherwise")
        {
            Otherwise.Type = newChild;
            return true;
        }

        return false;
    }
}
