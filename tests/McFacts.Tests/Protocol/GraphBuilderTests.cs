using McFacts.Protocol.Graph;
using McFacts.Protocol.Repository;
using Protodef;

namespace McFacts.Tests;

/// <summary>
/// <see cref="ProtocolGraphBuilder.Build"/> is a query over immutable data: calling it twice on the
/// same builder has to answer the same thing, not return one build merged into another.
/// </summary>
public class GraphBuilderTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void TwoBuildsProduceTheSameGraph()
    {
        var builder = new ProtocolGraphBuilder(new StubRepository());

        var first = builder.Build();
        var second = builder.Build();

        Assert.Equal(first.Nodes.Count, second.Nodes.Count);
        Assert.Equal(first.Edges.Count, second.Edges.Count);
        Assert.Equal(first.Stats.PacketCount, second.Stats.PacketCount);
        Assert.Equal(first.Stats.EdgeCount, second.Stats.EdgeCount);
        Assert.Equal(first.Stats.PacketsByTier, second.Stats.PacketsByTier);
        Assert.Equal(
            first.Stats.TopShapes.Select(rank => (rank.Label, rank.Count)),
            second.Stats.TopShapes.Select(rank => (rank.Label, rank.Count)));
    }

    private sealed class StubRepository : IProtocolRepository
    {
        private readonly TypeHistory _packetHistory;
        private readonly TypeHistory _typeHistory;

        public StubRepository()
        {
            var fields = TypeFactory.Container(
                ("id", new Protodef.Primitive.ProtodefVarInt()),
                ("name", new Protodef.Primitive.ProtodefString()));

            _packetHistory = new TypeHistory
            {
                Id = "play.toClient.sample",
                Name = "Sample",
                History = { [Range] = fields }
            };

            _typeHistory = new TypeHistory
            {
                Id = "play.toClient.sample_type",
                Name = "SampleType",
                History = { [Range] = TypeFactory.Container(("value", new Protodef.Primitive.ProtodefVarInt())) }
            };
        }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IReadOnlyList<ProtocolVersionEntry> GetVersions() => [];

        public IEnumerable<string> GetTypes() => [_typeHistory.Id];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() =>
            new()
            {
                ["play.toClient"] = new()
                {
                    ["sample"] = new PacketDefinition("play.toClient", "Sample", _packetHistory)
                }
            };

        public PacketDefinition GetPacket(string id) => GetPackets()["play.toClient"]["sample"];

        public PacketDefinition GetPacket(string nameSpace, string name) => GetPacket(nameSpace + "." + name);

        public IEnumerable<string> GetPacketMappers() => [_packetHistory.Id];

        public TypeHistory GetTypeHistory(string id) => _typeHistory;

        public bool ContainsPacket(string id) => id == _packetHistory.Id;
    }
}
