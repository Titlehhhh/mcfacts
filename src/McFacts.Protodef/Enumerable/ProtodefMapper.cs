namespace Protodef.Enumerable;

public sealed class ProtodefMapper : ProtodefType
{
    public ProtodefMapper(ProtodefType type, Dictionary<string, string> mappings)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(mappings);
        Type = type;
        Mappings = new Dictionary<string, string>(mappings, StringComparer.Ordinal);
    }

    private ProtodefMapper(ProtodefMapper other)
    {
        Type = (ProtodefType)other.Type.Clone();
        Mappings = new Dictionary<string, string>(other.Mappings);
    }

    public ProtodefType Type { get; private set; }

    public Dictionary<string, string> Mappings { get; } = new();

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            yield return new KeyValuePair<string?, ProtodefType>("type", Type);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        Type = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefMapper(this), this);
    }
}
