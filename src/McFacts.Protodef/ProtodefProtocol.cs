using System.Runtime.Serialization;
using System.Text.Json;
using Protodef;

namespace Protodef;

public class ProtodefProtocol : ProtodefType
{
    public ProtodefProtocol(Dictionary<string, ProtodefType> types, Dictionary<string, ProtodefNamespace> namespaces)
    {
        Types = types;
        Namespaces = namespaces;
    }

    private ProtodefProtocol(ProtodefProtocol other)
    {
        Namespaces = other.Namespaces
            .Select(x => new KeyValuePair<string, ProtodefNamespace>(x.Key, (ProtodefNamespace)x.Value.Clone()))
            .ToDictionary();

        Types = other.Types
            .Select(x => new KeyValuePair<string, ProtodefType>(x.Key, (ProtodefType)x.Value.Clone()))
            .ToDictionary();
    }

    public ProtodefType FindType(string typeName)
    {
        if (TryFindType(typeName, out var type) && type is not null)
            return type;
        throw new KeyNotFoundException($"Type '{typeName}' not found");
    }

    protected override IEnumerable<KeyValuePair<string?, ProtodefType>> ChildrenImpl
    {
        get
        {
            foreach (var kv in Types)
            {
                if (kv.Value is null) continue;
                yield return new KeyValuePair<string?, ProtodefType>(kv.Key, kv.Value);
            }

            foreach (var kv in Namespaces)
            {
                if (kv.Value is null) continue;
                yield return new KeyValuePair<string?, ProtodefType>(kv.Key, kv.Value);
            }
        }
    }

    public override bool TryReplaceChild(string? key, ProtodefType oldChild, ProtodefType newChild)
    {
        ArgumentNullException.ThrowIfNull(newChild);

        var candidates = new List<KeyValuePair<string?, ProtodefType>>();
        var isNamespace = new List<bool>();

        foreach (var kv in Types)
        {
            if (kv.Value is null) continue;
            candidates.Add(new KeyValuePair<string?, ProtodefType>(kv.Key, kv.Value));
            isNamespace.Add(false);
        }

        foreach (var kv in Namespaces)
        {
            candidates.Add(new KeyValuePair<string?, ProtodefType>(kv.Key, kv.Value));
            isNamespace.Add(true);
        }

        if (!TrySelectChild(key, oldChild, candidates, out var matchedKey))
            return false;

        var index = candidates.FindIndex(c => c.Key == matchedKey && ReferenceEquals(c.Value, oldChild));
        if (isNamespace[index] && newChild is not ProtodefNamespace)
            return false;

        DetachChild(oldChild);
        if (isNamespace[index])
            Namespaces[matchedKey!] = (ProtodefNamespace)newChild;
        else
            Types[matchedKey!] = newChild;
        AttachChild(newChild, matchedKey);
        return true;
    }

    public bool TryFindType(string typeName, out ProtodefType? type)
    {
        if (Types is null)
            throw new InvalidOperationException("Types dictionary is null");
        if (Namespaces is null)
            throw new InvalidOperationException("Namespaces dictionary is null");

        if (Types.TryGetValue(typeName, out type) && type is not null)
            return true;

        foreach (var ns in EnumerateNamespaces())
        {
            if (ns.Types.TryGetValue(typeName, out type) && type is not null)
                return true;
        }

        type = null;
        return false;
    }

    public IEnumerable<KeyValuePair<string, ProtodefType>> EnumerateTypes()
    {
        foreach (var kv in Types)
        {
            if (kv.Value is null) continue;
            yield return kv;
        }

        var concreteNamespaces = EnumerateNamespaces()
            .SelectMany(ns => ns.Types.Where(item => item.Value is not null));

        foreach (var item in concreteNamespaces)
            yield return item;
    }
    
    public Dictionary<string, ProtodefType> Types { get; set; }

    public Dictionary<string, ProtodefNamespace> Namespaces { get; }

    public override object Clone()
    {
        return FinishClone(new ProtodefProtocol(this), this);
    }

    public ProtodefType? this[string path] => GetTypeByPath(path);

    public bool TryGetType(string path, out ProtodefType? type)
    {
        type = GetTypeByPath(path);
        return type is not null;
    }

    public ProtodefType? GetTypeByPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        var segments = path.Split('.');
        if (!Namespaces.TryGetValue(segments[0], out var ns)) return null;

        ProtodefType? current = ns;
        for (var i = 1; i < segments.Length; i++)
        {
            if (string.IsNullOrEmpty(segments[i])) return null;
            if (current is not ProtodefNamespace owner) return null;
            if (!owner.Types.TryGetValue(segments[i], out current) || current is null) return null;
        }

        return current;
    }

    public static ProtodefProtocol Deserialize(string json, string? sourcePath = null)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Dictionary<string, ProtodefType> types = new();
        Dictionary<string, ProtodefNamespace> namespaces = new();

        foreach (var item in root.EnumerateObject())
        {
            if (item.Name == "types")
            {
                ParseGlobalTypes(item.Value, sourcePath, types);
                continue;
            }

            var namespaceObj = ParseNamespace(item.Value, sourcePath, item.Name);
            namespaces[item.Name] = namespaceObj;
        }

        var protocol = new ProtodefProtocol(types, namespaces);
        foreach (var item in namespaces)
        {
            if (item.Value is null) continue;
            item.Value.ParentName = item.Key;
            item.Value.Parent = protocol;
            item.Value.OnDeserialized();
        }

        foreach (var item in types)
        {
            if (item.Value is null) continue;
            item.Value.ParentName = item.Key;
            item.Value.Parent = protocol;
            item.Value.OnDeserialized();
        }

        return protocol;
    }

    private static void ParseGlobalTypes(
        JsonElement value,
        string? sourcePath,
        Dictionary<string, ProtodefType> types)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new JsonException("The 'types' section must be an object.");

        foreach (var prop in value.EnumerateObject())
        {
            try
            {
                types[prop.Name] = ProtodefJsonReader.ReadType(prop.Value, sourcePath, prop.Name);
            }
            catch (Exception e)
            {
                throw new JsonException($"Failed to deserialize type '{prop.Name}'", e);
            }
        }
    }

    private static ProtodefNamespace ParseNamespace(JsonElement element, string? sourcePath, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException("Invalid namespace format.");

        var types = new Dictionary<string, ProtodefType>();
        foreach (var item in element.EnumerateObject())
        {
            if (item.NameEquals("types"))
            {
                ParseTypeDictionaryInto(item.Value, sourcePath, path, types);
                continue;
            }

            var namespaceObj = ParseNamespace(item.Value, sourcePath, $"{path}.{item.Name}");
            types[item.Name] = namespaceObj;
            namespaceObj.OnDeserialized();
        }

        return new ProtodefNamespace { Types = types };
    }

    private static void ParseTypeDictionaryInto(
        JsonElement element,
        string? sourcePath,
        string path,
        Dictionary<string, ProtodefType> types)
    {
        foreach (var type in ParseTypeDictionary(element, sourcePath, path))
            types[type.Key] = type.Value;
    }

    private static Dictionary<string, ProtodefType> ParseTypeDictionary(
        JsonElement element,
        string? sourcePath,
        string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException("A 'types' section must be an object.");

        var types = new Dictionary<string, ProtodefType>();
        foreach (var prop in element.EnumerateObject())
            types[prop.Name] = ProtodefJsonReader.ReadType(prop.Value, sourcePath, $"{path}.{prop.Name}");
        return types;
    }

    public IEnumerable<FullnameNamespace> EnumerateNamespaces()
    {
        foreach (var kv in Namespaces)
        {
            string rootName = kv.Key;
            foreach (var ns in EnumerateNamespaces(rootName, kv.Value))
                yield return ns;
        }
    }


    private IEnumerable<FullnameNamespace> EnumerateNamespaces(string prefix, ProtodefNamespace ns)
    {
        foreach (var childKv in ns.Types)
        {
            if (childKv.Value is not ProtodefNamespace childNs)
                continue;

            string childFull = string.IsNullOrEmpty(prefix) ? childKv.Key : $"{prefix}.{childKv.Key}";
            foreach (var sub in EnumerateNamespaces(childFull, childNs))
                yield return sub;
        }

        var concreteTypes = ns.Types
            .Where(kv => kv.Value is not null && kv.Value is not ProtodefNamespace)
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        if (concreteTypes.Count > 0)
        {
            yield return new FullnameNamespace(prefix, concreteTypes);
        }
    }
}