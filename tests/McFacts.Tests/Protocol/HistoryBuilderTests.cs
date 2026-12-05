using McFacts.Protocol.Repository;
using ProtoCore;
using Protodef;
using TruePath;

namespace McFacts.Tests;

public class HistoryBuilderTests
{
    [Fact]
    public void HistoryOfAMovementFlagsTypeBuildsWithoutSpecificVersions()
    {
        var protocol = ProtodefProtocol.Deserialize(
            """
            {"play": {"toServer": {"types": {"MovementFlags": "u8"}}}}
            """);

        var map = new ProtocolCatalog();
        map.Protocols.Add(1, new ProtocolInfo(
            1,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            protocol,
            new SortedSet<string> { "1.0" }));

        var types = HistoryBuilder.Build(map);

        var key = Assert.Single(types.Keys);
        Assert.Equal("play.toServer.MovementFlags", key);
        Assert.Equal("MovementFlags", types[key].Name);
    }
}
