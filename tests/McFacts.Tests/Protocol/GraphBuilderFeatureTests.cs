using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using McFacts.Protocol.Graph;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Tests;

public class GraphBuilderFeatureTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void CaseIsSetOnlyOnSwitchChildren()
    {
        var graph = Build(SwitchPacket());

        Assert.Equal("a", Edge(graph, "payload.a").Case);
        Assert.Equal("b", Edge(graph, "payload.b").Case);
        Assert.Null(Edge(graph, "payload").Case);
        Assert.Null(Edge(graph, "payload.a.x").Case);
        Assert.Null(Edge(graph, "id").Case);
    }

    [Fact]
    public void VoidPacketCreatesNoEdgesOrNativeNode()
    {
        var packet = Packet("play.toClient", "empty", (Range, new ProtodefVoid()));
        var graph = Build(packet);

        Assert.Empty(graph.Edges);
        Assert.DoesNotContain(graph.Nodes, node => node.Id == "native:void");
    }

    [Fact]
    public void SameTypeHasTheSameLabelInNodesAndTopNamedTypes()
    {
        var packet = Packet(
            "play.toClient",
            "sample",
            (Range, TypeFactory.Container(("value", new ProtodefCustomType("play.toClient.some_type")))));
        var type = TypeHistoryOf(
            "play.toClient.some_type",
            (Range, TypeFactory.Container(("id", new ProtodefVarInt()))));
        var graph = Build(packet, type);

        var node = graph.Nodes.Single(item => item.Id == "type:play.toClient.some_type");
        var rank = graph.Stats.TopNamedTypes.Single(item => item.Id == node.Id);

        Assert.Equal("some_type", node.Label);
        Assert.Equal(node.Label, rank.Label);
    }

    [Fact]
    public void TopShapesCountsOwnersNotVersions()
    {
        var history = new TypeHistory
        {
            Id = "play.toClient.sample",
            Name = "Sample",
            History = new Dictionary<ProtocolRange, ProtodefType?>
            {
                [new ProtocolRange(735, 750)] = TypeFactory.Container(("list", ListOfVarInt())),
                [new ProtocolRange(751, 777)] = TypeFactory.Container(("list", ListOfVarInt()))
            }
        };
        var graph = Build(new PacketDefinition("play.toClient", "sample", history));

        var array = graph.Stats.TopShapes.Single(rank => rank.Id == "shape:array");
        Assert.Equal(1, array.Count);
        Assert.DoesNotContain(graph.Stats.TopShapes, rank => rank.Id == "shape:container");
    }

    [Fact]
    public void ParallelBuildsReturnTheSameGraph()
    {
        var builder = new ProtocolGraphBuilder(new StubRepository([SwitchPacket()], []));
        var expected = Fingerprint(builder.Build());

        var results = new string[16];
        Parallel.For(0, results.Length, index => results[index] = Fingerprint(builder.Build()));

        Assert.All(results, result => Assert.Equal(expected, result));
    }

    private static string Fingerprint(ProtocolGraph graph) =>
        string.Join("\n", graph.Nodes.Select(node => $"{node.Id}|{node.Label}|{node.Kind}|{node.ReuseCount}"))
        + "\n--\n"
        + string.Join("\n", graph.Edges.Select(edge => $"{edge.Id}|{edge.From}|{edge.To}|{edge.Case}"));

    private static ProtocolGraphEdge Edge(ProtocolGraph graph, string fieldPath) =>
        graph.Edges.Single(edge => edge.From == "packet:play.toClient.sample" && edge.FieldPath == fieldPath);

    private static ProtocolGraph Build(params PacketDefinition[] packets) =>
        new ProtocolGraphBuilder(new StubRepository(packets, [])).Build();

    private static ProtocolGraph Build(PacketDefinition packet, TypeHistory type) =>
        new ProtocolGraphBuilder(new StubRepository([packet], [type])).Build();

    private static PacketDefinition SwitchPacket()
    {
        var container = TypeFactory.Container(
            ("id", new ProtodefVarInt()),
            ("payload", new ProtodefSwitch
            {
                CompareTo = "id",
                Fields = new Dictionary<string, ProtodefType>
                {
                    ["a"] = TypeFactory.Container(("x", new ProtodefVarInt())),
                    ["b"] = TypeFactory.Container(("y", new ProtodefVarInt()))
                }
            }));
        return Packet("play.toClient", "sample", (Range, container));
    }

    private static PacketDefinition Packet(string ns, string name, params (ProtocolRange Range, ProtodefType Type)[] ranges) =>
        new(ns, name, TypeHistoryOf($"{ns}.{name}", ranges));

    private static TypeHistory TypeHistoryOf(string id, params (ProtocolRange Range, ProtodefType Type)[] ranges)
    {
        var history = new Dictionary<ProtocolRange, ProtodefType?>();
        foreach (var (range, type) in ranges)
            history[range] = type;

        return new TypeHistory { Id = id, Name = id[(id.LastIndexOf('.') + 1)..], History = history };
    }

    private static ProtodefArray ListOfVarInt() => new() { Type = new ProtodefVarInt() };

    private sealed class StubRepository(PacketDefinition[] packets, TypeHistory[] types) : IProtocolRepository
    {
        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => types.Select(type => type.Id);

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() =>
            packets
                .GroupBy(packet => packet.Namespace)
                .ToDictionary(
                    group => group.Key,
                    group => group.ToDictionary(packet => packet.Name));

        public PacketDefinition GetPacket(string id) =>
            packets.Single(packet => $"{packet.Namespace}.{packet.Name}" == id);

        public PacketDefinition GetPacket(string nameSpace, string name) =>
            packets.Single(packet => packet.Namespace == nameSpace && packet.Name == name);

        public TypeHistory GetTypeHistory(string id) =>
            types.Single(type => type.Id == id);

        public bool ContainsPacket(string id) =>
            packets.Any(packet => $"{packet.Namespace}.{packet.Name}" == id);
    }
}
