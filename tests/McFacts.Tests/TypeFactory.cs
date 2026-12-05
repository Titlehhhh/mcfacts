using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

internal static class TypeFactory
{
    public static ProtodefType Parse(string typeJson, string name = "T")
    {
        var protocol = ProtodefProtocol.Deserialize($"{{\"types\":{{\"{name}\":{typeJson}}}}}");
        return protocol.FindType(name);
    }

    public static ProtodefContainer Container(params (string? Name, ProtodefType Type)[] fields)
    {
        var list = new List<ProtodefContainerField>();
        foreach (var (name, type) in fields)
            list.Add(name is null
                ? new ProtodefContainerField(true, null, type)
                : new ProtodefContainerField(null, name, type));
        return new ProtodefContainer(list);
    }
}
