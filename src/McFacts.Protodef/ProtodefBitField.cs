using System.Collections;

namespace Protodef;

public sealed class ProtodefBitField : ProtodefType, IEnumerable<ProtodefBitFieldNode>
{
    private readonly List<ProtodefBitFieldNode> nodes = new();

    public ProtodefBitField(List<ProtodefBitFieldNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        this.nodes = new List<ProtodefBitFieldNode>(nodes);
    }

    private ProtodefBitField(ProtodefBitField other)
    {
        nodes = other.nodes
            .Select(x => x.Clone())
            .Cast<ProtodefBitFieldNode>()
            .ToList();
    }

    

    public IEnumerator<ProtodefBitFieldNode> GetEnumerator()
    {
        return nodes.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return nodes.GetEnumerator();
    }

    public override object Clone()
    {
        return FinishClone(new ProtodefBitField(this), this);
    }
}