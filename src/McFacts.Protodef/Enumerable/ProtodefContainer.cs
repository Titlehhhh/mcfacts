namespace Protodef.Enumerable;

public sealed class ProtodefContainer : ProtodefType
{
    private readonly List<ProtodefContainerField> _fields;

    public IReadOnlyList<ProtodefContainerField> Fields => _fields;

    public ProtodefContainer(List<ProtodefContainerField> fields)
    {
        _fields = fields is null ? new List<ProtodefContainerField>() : new List<ProtodefContainerField>(fields);
        ReindexFields();
    }

    private ProtodefContainer(ProtodefContainer other)
    {
        _fields = new List<ProtodefContainerField>(other._fields.Count);
        foreach (var field in other._fields)
            _fields.Add(field.Clone());
        ReindexFields();
    }

    public void ReindexFields()
    {
        for (var i = 0; i < _fields.Count; i++)
            _fields[i].WireIndex = i;
    }

    public void AddField(ProtodefContainerField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        _fields.Add(field);
        AttachField(field);
        ReindexFields();
    }

    public void InsertField(int index, ProtodefContainerField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        _fields.Insert(index, field);
        AttachField(field);
        ReindexFields();
    }

    public bool RemoveField(ProtodefContainerField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!_fields.Remove(field)) return false;
        DetachChild(field.Type);
        ReindexFields();
        return true;
    }

    public ProtodefType this[string name]
    {
        get
        {
            foreach (var item in _fields)
            {
                if (item.Name == name)
                    return item.Type;
            }

            throw new KeyNotFoundException();
        }
    }

    public T GetField<T>(string name) where T : ProtodefType
    {
        foreach (var item in _fields)
        {
            if (item.Name == name)
                return (T)item.Type;
        }

        throw new KeyNotFoundException();
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);

        var candidates = _fields
            .Select(field => new KeyValuePair<string?, ProtodefType>(field.Name, field.Type))
            .ToList();

        if (!TrySelectChild(key, oldChild, candidates, out var matchedKey))
            return false;

        var target = _fields.First(field => field.Name == matchedKey && ReferenceEquals(field.Type, oldChild));
        DetachChild(oldChild);
        target.Type = newChild;
        AttachChild(newChild, target.Name);
        ReindexFields();
        return true;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefContainer(this), this);
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl =>
        _fields.Select(f => new KeyValuePair<string?, ProtodefType>(f.Name, f.Type));

    private void AttachField(ProtodefContainerField field)
    {
        field.Type.Parent = this;
        field.Type.ParentName = field.Name;
    }
}
