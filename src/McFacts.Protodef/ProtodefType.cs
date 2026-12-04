using System.Collections;
using System.Text.Json.Nodes;

namespace Protodef;

/// <summary>
/// A node of the ProtoDef type model. Nodes are identities, not values: two separately built trees
/// that describe the same wire format are different nodes with different <see cref="Parent"/>
/// chains. Equality is therefore reference equality (no <c>Equals</c> or <c>==</c> overrides);
/// structural comparison lives in <see cref="Comparers.ProtodefTypeStructuralComparer"/>.
/// </summary>
public abstract class ProtodefType : ICloneable
{
    public virtual string ToJson()
    {
        return ProtodefJsonWriter.ToJson(this);
    }

    /// <summary>
    /// The same JSON shape as <see cref="ToJson"/>, as a node that callers can embed in a larger
    /// payload. This is the public door to the writer for the protocol layer.
    /// </summary>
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

    public T? GetByPath<T>(string path) where T : ProtodefType
    {
        return (T?)GetByPath(path);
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

    public virtual string? GetClrType()
    {
        return null;
    }

    /// <summary>
    /// Replaces <paramref name="oldChild"/> with <paramref name="newChild"/> when it is one of this
    /// node's children. <paramref name="oldChild"/> is matched by reference: structurally equal
    /// siblings are different nodes and must not be swapped. <paramref name="key"/> may be null —
    /// anonymous container fields have no name — in which case only the reference match applies.
    /// </summary>
    public virtual bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(oldChild);
        ArgumentNullException.ThrowIfNull(newChild);
        return false;
    }

    protected virtual IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl => [];

    public IEnumerable<KeyValuePair<string?, ProtodefType>> Children => ChildrenImpl;
}