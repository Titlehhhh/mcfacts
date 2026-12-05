using System.Collections.Generic;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;
using MinecraftData;
using Protodef;
using Protodef.Primitive;

namespace McFacts.Tests;

public class TypeResolutionTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Theory]
    [InlineData("slot")]
    [InlineData("SLOT")]
    [InlineData("Slot")]
    [InlineData("type:slot")]
    [InlineData("type:Slot")]
    public void TypeSchemaResolvesCaseInsensitiveWithOptionalPrefix(string id)
    {
        var result = new ProtocolQueryService(new StubRepository()).GetTypeSchema(id, OutputFormat.Json);

        Assert.Equal("Slot", result.Id);
    }

    [Fact]
    public void DependenciesResolveTypeCaseInsensitive()
    {
        var result = new ProtocolUsageQueries(new StubRepository()).GetDependencies("slot");

        Assert.Equal("type:Slot", result.Id);
    }

    [Fact]
    public void UsersResolveTypeCaseInsensitive()
    {
        var users = new ProtocolUsageQueries(new StubRepository()).GetUsers("type:slot");

        Assert.Empty(users);
    }

    private sealed class StubRepository : IProtocolRepository
    {
        private readonly TypeHistory _type;

        public StubRepository()
        {
            _type = new TypeHistory
            {
                Id = "Slot",
                Name = "Slot",
                History = new Dictionary<ProtocolRange, ProtodefType?>
                {
                    [Range] = TypeFactory.Container(("id", new ProtodefVarInt()))
                }
            };
        }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => [_type.Id];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() => new();

        public PacketDefinition GetPacket(string id) =>
            throw new ProtocolNotFoundException($"No packet found with id {id}");

        public PacketDefinition GetPacket(string nameSpace, string name) =>
            throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");

        public TypeHistory GetTypeHistory(string id) =>
            string.Equals(id, _type.Id, System.StringComparison.Ordinal)
                ? _type
                : throw new ProtocolNotFoundException($"No type found with name {id}");

        public bool ContainsPacket(string id) => false;
    }
}
