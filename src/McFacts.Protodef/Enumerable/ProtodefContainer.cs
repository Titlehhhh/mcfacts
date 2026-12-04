namespace Protodef.Enumerable;

public sealed class ProtodefContainer : ProtodefType
{
    public List<ProtodefContainerField> Fields { get; set; } = new();

    public ProtodefContainer(List<ProtodefContainerField> fields)
    {
        Fields = fields ?? new();
        ReindexFields();
    }

    public bool Contains(string name) => Fields.Exists(x => x.Name == name);

    public void ReindexFields()
    {
        for (var i = 0; i < Fields.Count; i++)
        {
            Fields[i].WireIndex = i;
        }
    }

    private ProtodefContainer(ProtodefContainer other)
    {
        foreach (var field in other.Fields)
        {
            var fieldClone = (ProtodefContainerField)field.Clone();
            //fieldClone.Parent = this;
            Fields.Add(fieldClone);
        }

        ReindexFields();
    }


    public ProtodefType this[string name]
    {
        get
        {
            foreach (var item in Fields)
            {
                if (item.Name == name)
                    return item.Type;
            }

            throw new KeyNotFoundException();
        }
    }

    public T GetFiled<T>(string name) where T : ProtodefType
    {
        foreach (var item in Fields)
        {
            if (item.Name == name)
                return (T)item.Type;
        }
        throw new KeyNotFoundException();
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        base.TryReplaceChild(key, oldChild, newChild);
        foreach (var field in Fields)
        {
            if (ReferenceEquals(field.Type, oldChild) || (key is not null && field.Name == key))
            {
                field.Type = newChild;
                return true;
            }
        }
        return false;
    }

    public override object Clone()
    {
        return new ProtodefContainer(this);
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl =>
        Fields.Select(f => new KeyValuePair<string?, ProtodefType>(f.Name, f.Type));
}
