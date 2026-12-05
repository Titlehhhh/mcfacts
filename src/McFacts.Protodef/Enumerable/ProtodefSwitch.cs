using System.Diagnostics.CodeAnalysis;

namespace Protodef.Enumerable;

public class ProtodefSwitch : ProtodefType
{
    public required string CompareTo { get; set; }

    public string? CompareToValue { get; set; }

    public Dictionary<string, ProtodefType>? Fields { get; set; }

    public ProtodefType? Default { get; set; }

    public ProtodefSwitch()
    {
    }

    [SetsRequiredMembers]
    protected ProtodefSwitch(ProtodefSwitch other)
    {
        CompareTo = other.CompareTo;
        CompareToValue = other.CompareToValue;
        Fields = other.Fields?.ToDictionary(
            kv => kv.Key,
            kv => (ProtodefType)kv.Value.Clone());
        Default = (ProtodefType?)other.Default?.Clone();
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            if (Fields is not null)
            {
                foreach (var item in Fields)
                    yield return new KeyValuePair<string?, ProtodefType>(item.Key, item.Value);
            }

            if (Default is not null)
                yield return new KeyValuePair<string?, ProtodefType>("default", Default);
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);

        var candidates = new List<KeyValuePair<string?, ProtodefType>>();
        var isDefault = new List<bool>();

        if (Fields is not null)
        {
            foreach (var item in Fields)
            {
                candidates.Add(new KeyValuePair<string?, ProtodefType>(item.Key, item.Value));
                isDefault.Add(false);
            }
        }

        if (Default is not null)
        {
            candidates.Add(new KeyValuePair<string?, ProtodefType>("default", Default));
            isDefault.Add(true);
        }

        if (!TrySelectChild(key, oldChild, candidates, out var matchedKey))
            return false;

        var index = candidates.FindIndex(c => c.Key == matchedKey && ReferenceEquals(c.Value, oldChild));
        DetachChild(oldChild);
        if (isDefault[index])
            Default = newChild;
        else
            Fields![matchedKey!] = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefSwitch(this), this);
    }
}
