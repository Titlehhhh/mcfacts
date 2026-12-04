namespace Protodef.Enumerable;

public sealed class ProtodefMapper : ProtodefType
{
    public ProtodefMapper(ProtodefType type, Dictionary<string, string> mappings)
    {
        Type = type;
        Mappings = mappings;
    }

    private ProtodefMapper(ProtodefMapper other)
    {
        Type = (ProtodefType)other.Type.Clone();
        Mappings = new Dictionary<string, string>(other.Mappings);
    }

    public ProtodefType Type { get; }

    public Dictionary<string, string> Mappings { get; } = new();

    public override object Clone()
    {
        return new ProtodefMapper(this);
    }
}
