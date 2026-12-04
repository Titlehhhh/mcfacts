using McFacts.Protocol.Repository;
using ProtoCore;
using Protodef;
using TruePath;

namespace McFacts.Tests;

/// <summary>
/// Case-only type collisions are merged into one history under a derived key. That key has to be
/// resolvable by <c>FindType</c>, which is how a packet field that references the type by its
/// declared name gets its schema back.
/// </summary>
public class TypeKeyTests
{
    [Fact]
    public void MultiGroupTypeIsFoundByName()
    {
        var protocol = ProtodefProtocol.Deserialize(
            """
            {"play": {"toClient": {"types": {"foo": "varint", "Foo": "varint"}}}}
            """);

        var map = new ProtocolCatalog();
        map.Protocols.Add(1, new ProtocolInfo(
            1,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            protocol,
            new SortedSet<string> { "1.0" }));

        var types = HistoryBuilder.Build(map);

        var key = Assert.Single(types.Keys);
        Assert.Equal("play.toClient.Foo", key);

        var found = ProtocolRepository.FindType("play.toClient", "foo", types);
        Assert.Equal(key, found.Id);
    }

    [Fact]
    public void NameOnlyGroupKeyIsFoundByName()
    {
        var protocol = ProtodefProtocol.Deserialize(
            """
            {"types": {"slot": "varint", "Slot": "varint"}}
            """);

        var map = new ProtocolCatalog();
        map.Protocols.Add(1, new ProtocolInfo(
            1,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            protocol,
            new SortedSet<string> { "1.0" }));

        var types = HistoryBuilder.Build(map);

        var key = Assert.Single(types.Keys);
        Assert.Equal("Slot", key);
        Assert.Equal(key, ProtocolRepository.FindType("play.toClient", "slot", types).Id);
    }

    [Fact]
    public void CanonicalizeOnlyTouchesTheLastSegment()
    {
        Assert.Equal("play.toClient.Foo", TypeKey.Canonicalize("play.toClient.foo"));
        Assert.Equal("Slot", TypeKey.Canonicalize("slot"));
        Assert.Equal("play.toClient.Foo", TypeKey.Canonicalize("play.toClient.Foo"));
    }
}
