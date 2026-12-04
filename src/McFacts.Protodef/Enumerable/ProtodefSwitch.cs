namespace Protodef.Enumerable;

public class ProtodefSwitch : ProtodefType
{
    //TODO path parser
    public string CompareTo { get; set; }

    public string? CompareToValue { get; set; }

    public Dictionary<string, ProtodefType>? Fields { get; set; }

    public ProtodefType? Default { get; set; }

    public ProtodefSwitch()
    {
    }

    /// <summary>
    /// Copies every field. A clone is what the graph/usage/RAG walkers scan, so a dropped field
    /// silently changes the JSON they emit.
    /// </summary>
    protected ProtodefSwitch(ProtodefSwitch other)
    {
        CompareTo = other.CompareTo;
        CompareToValue = other.CompareToValue;
        Fields = other.Fields?.ToDictionary(
            kv => kv.Key,
            kv => (ProtodefType)kv.Value.Clone());
        Default = (ProtodefType?)other.Default?.Clone();

        if (Default is not null)
            Default.Parent = this;
        if (Fields is not null)
            foreach (var field in Fields)
                field.Value.Parent = this;
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            if (Fields is null)
                yield break;
            
            foreach (var item in Fields)
                yield return new KeyValuePair<string?, ProtodefType>(item.Key, item.Value);
            if (Default is not null)
                yield return new KeyValuePair<string?, ProtodefType>("default", Default);
        }
    }
    
    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        base.TryReplaceChild(key, oldChild, newChild);
        if (Fields is not null)
        {
            foreach (var kv in Fields)
            {
                if (ReferenceEquals(kv.Value, oldChild) || kv.Key == key)
                {
                    Fields[kv.Key] = newChild;
                    return true;
                }
            }
        }

        if (ReferenceEquals(Default, oldChild) || key == "default")
        {
            Default = newChild;
            return true;
        }

        return false;
    }

    public override object Clone()
    {
        return new ProtodefSwitch(this);
    }
}
