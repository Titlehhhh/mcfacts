using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using MinecraftData;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Tests;

public class UsageCaseTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void CaseIsSetOnlyForSwitchCases()
    {
        var queries = new ProtocolUsageQueries(new StubRepository(SwitchPacket()));

        var users = queries.GetUsers("native:varint");

        Assert.Equal("a", users.Single(record => record.FieldPath == "payload.a").Case);
        Assert.Equal("b", users.Single(record => record.FieldPath == "payload.b").Case);
        Assert.Null(users.Single(record => record.FieldPath == "id").Case);
    }

    [Fact]
    public void OwnersAreMaterializedOncePerInstance()
    {
        var repository = new StubRepository(SwitchPacket());
        var queries = new ProtocolUsageQueries(repository);

        queries.GetUsage();
        queries.GetUsers("native:varint");
        queries.GetDependencies("play.toClient.sample");
        queries.GetUsage();

        Assert.Equal(1, repository.GetPacketsCalls);
    }

    private static PacketDefinition SwitchPacket()
    {
        var container = TypeFactory.Container(
            ("id", new ProtodefVarInt()),
            ("payload", new ProtodefSwitch
            {
                CompareTo = "id",
                Fields = new Dictionary<string, ProtodefType>
                {
                    ["a"] = new ProtodefVarInt(),
                    ["b"] = new ProtodefVarInt()
                }
            }));

        var history = new TypeHistory
        {
            Id = "play.toClient.sample",
            Name = "Sample",
            History = new Dictionary<ProtocolRange, ProtodefType?> { [Range] = container }
        };
        return new PacketDefinition("play.toClient", "sample", history);
    }

    private sealed class StubRepository(PacketDefinition packet) : IProtocolRepository
    {
        public int GetPacketsCalls { get; private set; }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => [];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets()
        {
            GetPacketsCalls++;
            return new()
            {
                [packet.Namespace] = new() { [packet.Name] = packet }
            };
        }

        public PacketDefinition GetPacket(string id) => packet;

        public PacketDefinition GetPacket(string nameSpace, string name) => packet;

        public TypeHistory GetTypeHistory(string id) =>
            throw new ProtocolNotFoundException($"No type found with name {id}");

        public bool ContainsPacket(string id) => $"{packet.Namespace}.{packet.Name}" == id;
    }
}
