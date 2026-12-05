using Protodef;
using Protodef.Enumerable;

namespace McFacts.Tests;

public class AnonymousFieldTests
{
    [Fact]
    public void PrimitiveResolvedCopyHandlesAnonymousField()
    {
        var protocol = ProtodefProtocol.Deserialize(
            """
            {
              "types": {"MyInt": "varint"},
              "play": {"toClient": {"types": {"Holder": ["container", [{"anon": true, "type": "MyInt"}]]}}}
            }
            """);

        var holder = protocol.FindType("Holder");

        var copy = holder.CreatePrimitiveResolvedCopy();

        var container = Assert.IsType<ProtodefContainer>(copy);
        var field = Assert.Single(container.Fields);
        Assert.Null(field.Name);
        Assert.IsType<Protodef.Primitive.ProtodefVarInt>(field.Type);
    }

    [Fact]
    public void BaseReplaceChildAcceptsNullKey()
    {
        var type = new ProtodefCustomType("X");

        Assert.False(type.TryReplaceChild(null, type, new ProtodefCustomType("Y")));
    }
}
