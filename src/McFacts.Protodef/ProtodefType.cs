using System.Collections;
using System.Text.Json.Nodes;

namespace Protodef;

public abstract class ProtodefType : ICloneable
{
    public virtual string ToJson()
    {
        return ProtodefJsonWriter.ToJson(this);
    }

    public JsonNode? ToJsonNode()
    {
        return ProtodefJsonWriter.ToNode(this);
    }

    public ProtodefType? Parent { get; set; }

    public string? ParentName { get; set; }


    public string Path
    {
        get
        {
            var parts = new List<string>();
            var current = this;

            while (current is not null)
            {
                if (!string.IsNullOrEmpty(current.ParentName))
                    parts.Add(current.ParentName);

                current = current.Parent;
            }

            parts.Reverse();
            return string.Join(".", parts);
        }
    }

    public ProtodefType? GetByPath(string path)
    {
        var parts = path.Split('.');
        var current = this;

        foreach (var part in parts)
        {
            if (current is null) return null;
            current = current.Children.FirstOrDefault(x => x.Key == part).Value;
        }

        return current;
    }

    public abstract object Clone();

    public void OnDeserialized()
    {
        foreach (var item in Children)
        {
            item.Value.Parent = this;
            item.Value.ParentName = item.Key;
        }
    }

    public void ReparentChildren()
    {
        foreach (var (name, child) in Children)
        {
            child.Parent = this;
            child.ParentName = name;
            child.ReparentChildren();
        }
    }

    protected T FinishClone<T>(T clone, ProtodefType source) where T : ProtodefType
    {
        clone.Parent = source.Parent;
        clone.ParentName = source.ParentName;
        clone.ReparentChildren();
        return clone;
    }

    protected static bool TrySelectChild(
        string? key,
        ProtodefType oldChild,
        IEnumerable<KeyValuePair<string?, ProtodefType>> candidates,
        out string? matchedKey)
    {
        ArgumentNullException.ThrowIfNull(oldChild);
        matchedKey = null;
        var matches = new List<string?>();
        foreach (var candidate in candidates)
        {
            if (ReferenceEquals(candidate.Value, oldChild))
                matches.Add(candidate.Key);
        }

        if (matches.Count == 0) return false;
        if (matches.Count == 1)
        {
            matchedKey = matches[0];
            return true;
        }

        if (key is not null && matches.Contains(key))
        {
            matchedKey = key;
            return true;
        }

        return false;
    }

    protected void AttachChild(ProtodefType child, string? name)
    {
        child.Parent = this;
        child.ParentName = name;
    }

    protected static void DetachChild(ProtodefType child)
    {
        child.Parent = null;
        child.ParentName = null;
    }

    public virtual bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(oldChild);
        ArgumentNullException.ThrowIfNull(newChild);
        return false;
    }

    protected virtual IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl => [];

    public IEnumerable<KeyValuePair<string?, ProtodefType>> Children => ChildrenImpl;
}