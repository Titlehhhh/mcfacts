namespace Protodef;

public sealed class ProtodefNamespace : ProtodefType
{
    public Dictionary<string, ProtodefType> Types { get; set; } = new();

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
        => Types
            .Where(x => x.Value is not null)
            .Select(x => new KeyValuePair<string?, ProtodefType>(x.Key, x.Value));

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);
        if (!TrySelectChild(key, oldChild, Children, out var matchedKey))
            return false;

        DetachChild(oldChild);
        Types[matchedKey!] = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        var owner = new ProtodefNamespace
        {
            Types = Types
                .Select(x => new KeyValuePair<string, ProtodefType>(x.Key, (ProtodefType)x.Value.Clone()))
                .ToDictionary()
        };

        return FinishClone(owner, this);
    }
}
