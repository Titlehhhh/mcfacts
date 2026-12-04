using System.Collections;

namespace Protodef;

public sealed class ProtodefNamespace : ProtodefType
{
    public Dictionary<string, ProtodefType> Types { get; set; } = new();

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
        => Types.Select(x 
            => new KeyValuePair<string?, ProtodefType>(x.Key, x.Value));

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        base.TryReplaceChild(key, oldChild, newChild);

        if (key is not null
            && Types.TryGetValue(key, out var candidate)
            && ReferenceEquals(candidate, oldChild))
        {
            Types[key] = newChild;
            return true;
        }

        foreach (var item in Types)
        {
            if (ReferenceEquals(item.Value, oldChild))
            {
                Types[item.Key] = newChild;
                return true;
            }
        }

        return false;
    }
    
    public override object Clone()
    {
        var owner = new ProtodefNamespace
        {
            Types = Types
                .Select(x => new KeyValuePair<string, ProtodefType>(x.Key, (ProtodefType)x.Value.Clone()))
                .ToDictionary()
        };

        foreach (var item in owner.Types) item.Value.Parent = owner;

        return owner;
    }
}
