using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using MinecraftData;
using Protodef;
using Protodef.Primitive;

namespace McFacts.Tests;

public class UsageQueriesTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void UnknownTargetIsNotFound()
    {
        var queries = new ProtocolUsageQueries(new StubRepository());

        var exception = Assert.Throws<ProtocolNotFoundException>(() => queries.GetUsers("no.such.thing"));

        Assert.Contains("no.such.thing", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PacketTargetIsKnownAndReturnsItsUsers()
    {
        var users = new ProtocolUsageQueries(new StubRepository()).GetUsers("play.toClient.sample");

        Assert.NotEmpty(users);
        Assert.All(users, user => Assert.Equal("packet:play.toClient.sample", user.TargetId));
    }

    [Fact]
    public void NativeTargetIsKnownAndReturnsItsUsers()
    {
        var users = new ProtocolUsageQueries(new StubRepository()).GetUsers("native:varint");

        Assert.NotEmpty(users);
    }

    [Fact]
    public void UnknownNativeTargetIsNotFound()
    {
        var queries = new ProtocolUsageQueries(new StubRepository());

        Assert.Throws<ProtocolNotFoundException>(() => queries.GetUsers("native:not_a_type"));
    }

    private sealed class StubRepository : IProtocolRepository
    {
        private readonly PacketDefinition _packet;

        public StubRepository()
        {
            var history = new TypeHistory
            {
                Id = "play.toClient.sample",
                Name = "Sample",
                History = new Dictionary<ProtocolRange, ProtodefType?>
                {
                    [Range] = TypeFactory.Container(
                        ("id", new ProtodefVarInt()),
                        ("name", new ProtodefString()))
                }
            };

            _packet = new PacketDefinition("play.toClient", "Sample", history);
        }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => [];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() =>
            new()
            {
                ["play.toClient"] = new()
                {
                    ["sample"] = _packet
                }
            };

        public PacketDefinition GetPacket(string id) => _packet;

        public PacketDefinition GetPacket(string nameSpace, string name) => _packet;

        public TypeHistory GetTypeHistory(string id) =>
            throw new ProtocolNotFoundException($"No type found with name {id}");

        public bool ContainsPacket(string id) => id == "play.toClient.sample";
    }
}
