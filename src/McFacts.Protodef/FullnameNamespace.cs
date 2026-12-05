using System.Collections.Generic;

namespace Protodef;

public struct FullnameNamespace
{
    public string Fullname { get; }
    public Dictionary<string, ProtodefType> Types { get; }

    public FullnameNamespace(string fullName, Dictionary<string, ProtodefType> types)
    {
        Fullname = fullName;
        Types = types;
    }
}
