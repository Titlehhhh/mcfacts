using McFacts.Protocol.Graph;
using McFacts.Protocol.Repository;
using Protodef;

namespace McFacts.Tests;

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

    [Fact]
    public void ExactNamespaceIncludesItsPackets()
    {
        var graph = new ProtocolGraphBuilder(new StubRepository()).Build(ns: "play.toClient");

        Assert.Contains(
            graph.Nodes,
            node => node.Kind == "packet" && node.Id == "packet:play.toClient.sample");
    }

    [Fact]
    public void ParentNamespaceIncludesNestedNamespaces()
    {
        var graph = new ProtocolGraphBuilder(new StubRepository()).Build(ns: "play");

        Assert.Contains(
            graph.Nodes,
            node => node.Kind == "packet" && node.Id == "packet:play.toClient.sample");
    }

    [Fact]
    public void NamespaceFilterAppliesToNamedTypeNodesToo()
    {
        var builder = new ProtocolGraphBuilder(new StubRepository());

        var inside = builder.Build(ns: "play.toClient");
        var outside = builder.Build(ns: "status");

        Assert.Contains(
            inside.Nodes,
            node => node.Kind == "namedType" && node.Id == "type:play.toClient.sample_type");
        Assert.Empty(outside.Nodes);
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
                History = new Dictionary<ProtocolRange, ProtodefType?> { [Range] = fields }
            };

            _typeHistory = new TypeHistory
            {
                Id = "play.toClient.sample_type",
                Name = "SampleType",
                History = new Dictionary<ProtocolRange, ProtodefType?>
                {
                    [Range] = TypeFactory.Container(("value", new Protodef.Primitive.ProtodefVarInt()))
                }
            };
        }

        public ProtocolRange GetSupportedProtocols() => Range;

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

        public TypeHistory GetTypeHistory(string id) => _typeHistory;

        public bool ContainsPacket(string id) => id == _packetHistory.Id;
    }
}
