using System;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using MinecraftData;
using Protodef;
using Protodef.Primitive;

namespace McFacts.Tests;

public class ProtocolQueryServiceTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void FilterRequiresEveryToken()
    {
        var types = Service().GetTypes("alpha|type");

        Assert.Equal(new[] { "play.toClient.alpha_type" }, types);
    }

    [Fact]
    public void EmptyFilterKeepsEverything()
    {
        var service = Service();

        Assert.Equal(2, service.GetTypes(null).Length);
        Assert.Equal(2, service.GetTypes("  ").Length);
    }

    [Fact]
    public void SeparatorOnlyFilterIsInvalid()
    {
        var service = Service();

        Assert.Throws<InvalidOptionValueException>(() => service.GetTypes("||"));
        Assert.Throws<InvalidOptionValueException>(() => service.GetPackets("||"));
    }

    [Fact]
    public void TypesByKindPropagatesFailuresInsteadOfReportingAnErrorKind()
    {
        var service = new ProtocolQueryService(new ThrowingRepository());

        Assert.Throws<InvalidOperationException>(() => service.GetTypesByKind());
    }

    private static ProtocolQueryService Service() => new(new StubRepository());

    private static PacketDefinition Packet(string ns, string name) =>
        new(ns, name, History($"{ns}.{name}", TypeFactory.Container(("id", new ProtodefVarInt()))));

    private static TypeHistory History(string id, ProtodefType type)
    {
        return new TypeHistory
        {
            Id = id,
            Name = id[(id.LastIndexOf('.') + 1)..],
            History = new Dictionary<ProtocolRange, ProtodefType?> { [Range] = type }
        };
    }

    private sealed class StubRepository : IProtocolRepository
    {
        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => ["play.toClient.alpha_type", "play.toClient.beta_type"];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() =>
            new()
            {
                ["play.toClient"] = new()
                {
                    ["alpha"] = Packet("play.toClient", "alpha"),
                    ["beta"] = Packet("play.toClient", "beta")
                }
            };

        public PacketDefinition GetPacket(string id) => Packet("play.toClient", "alpha");

        public PacketDefinition GetPacket(string nameSpace, string name) => Packet(nameSpace, name);

        public TypeHistory GetTypeHistory(string id) =>
            History(id, TypeFactory.Container(("id", new ProtodefVarInt())));

        public bool ContainsPacket(string id) => true;
    }

    private sealed class ThrowingRepository : IProtocolRepository
    {
        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => ["play.toClient.boom_type"];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() => new();

        public PacketDefinition GetPacket(string id) => throw new ProtocolNotFoundException(id);

        public PacketDefinition GetPacket(string nameSpace, string name) => throw new ProtocolNotFoundException(name);

        public TypeHistory GetTypeHistory(string id) =>
            throw new InvalidOperationException($"broken type {id}");

        public bool ContainsPacket(string id) => false;
    }
}
