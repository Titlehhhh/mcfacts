using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;
using Protodef;
using Protodef.Primitive;
using TruePath;

namespace McFacts.Tests;

public class RepositoryDeterminismTests
{
    private const string ValidPacketJson = """
        {
          "play": {
            "toClient": {
              "types": {
                "my_u8": "u8",
                "my_u16": "u16",
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha", "0x01": "beta" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "alpha": "my_u8", "beta": "my_u16" } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    private const string InlineContainerJson = """
        {
          "play": {
            "toClient": {
              "types": {
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "alpha": ["container", []] } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    private const string BadMappingJson = """
        {
          "play": {
            "toClient": {
              "types": {
                "my_u8": "u8",
                "my_u16": "u16",
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha", "zz": "beta" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "alpha": "my_u8", "beta": "my_u16" } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    [Fact]
    public void CaseVariantPathsProduceTheSameCanonicalKeyRegardlessOfInsertionOrder()
    {
        var first = BuildTypes(CaseVariantJson("Position", "position"));
        var second = BuildTypes(CaseVariantJson("position", "Position"));

        var firstKey = Assert.Single(first.Keys);
        var secondKey = Assert.Single(second.Keys);

        Assert.Equal("play.toClient.Position", firstKey);
        Assert.Equal(firstKey, secondKey);
        Assert.Equal(first[firstKey].Id, second[secondKey].Id);
        Assert.Equal(first[firstKey].Name, second[secondKey].Name);
        Assert.Equal(
            first[firstKey].History.Keys.ToArray(),
            second[secondKey].History.Keys.ToArray());
    }

    [Fact]
    public void TypeHistoryResolvesThroughEverySpellingOfTheGroup()
    {
        var map = BuildCatalog(CaseVariantJson("Position", "position"));
        var repository = CreateRepository(map);

        var canonical = repository.GetTypeHistory("play.toClient.Position");

        Assert.Same(canonical, repository.GetTypeHistory("play.toClient.position"));
        Assert.Same(canonical, repository.GetTypeHistory("play.toClient.POSITION"));
    }

    [Fact]
    public void InlineContainerInParamsThrowsDataExceptionWithPacketContext()
    {
        var repository = CreateRepository(BuildCatalog(InlineContainerJson));

        var error = Assert.Throws<ProtocolDataException>(() => repository.GetPacket("play.toClient.alpha"));

        Assert.Contains("play.toClient.alpha", error.Message);
        Assert.Contains("params", error.Message);
    }

    [Fact]
    public void ContainsPacketRejectsMalformedIdWithoutThrowing()
    {
        var repository = CreateRepository(BuildCatalog(ValidPacketJson));

        Assert.False(repository.ContainsPacket("garbage"));
        Assert.False(repository.ContainsPacket("a.b.c.d"));
        Assert.False(repository.ContainsPacket("play.toClient.missing"));
        Assert.True(repository.ContainsPacket("play.toClient.alpha"));
    }

    [Fact]
    public void InvalidMappingKeyThrowsDataExceptionWithContext()
    {
        var repository = CreateRepository(BuildCatalog(BadMappingJson));

        var error = Assert.Throws<ProtocolDataException>(() => repository.GetPacket("play.toClient.beta"));

        Assert.Contains("zz", error.Message);
        Assert.Contains("beta", error.Message);
        Assert.Contains("play.toClient", error.Message);
    }

    [Fact]
    public void HugeVersionRangeIsRejectedInsteadOfExpanded()
    {
        var left = new TypeHistory
        {
            Id = "left",
            Name = "Left",
            History = new Dictionary<ProtocolRange, ProtodefType?>
            {
                [new ProtocolRange(0, 2_000_000_000)] = new ProtodefVarInt()
            }
        };
        var right = new TypeHistory
        {
            Id = "right",
            Name = "Right",
            History = new Dictionary<ProtocolRange, ProtodefType?>
            {
                [new ProtocolRange(0, 0)] = new ProtodefVarInt()
            }
        };

        var error = Assert.Throws<ProtocolDataException>(
            () => HistoryBuilder.MergeTypeHistories(left, right));

        Assert.Contains("2000000000", error.Message);
    }

    private static string CaseVariantJson(string first, string second) =>
        "{\"play\": {\"toClient\": {\"types\": {"
        + $"\"{first}\": \"u8\", \"{second}\": \"u8\""
        + "}}}}";

    private static ProtocolCatalog BuildCatalog(string json)
    {
        var protocol = ProtodefProtocol.Deserialize(json);
        var map = new ProtocolCatalog();
        map.Protocols.Add(1, new ProtocolInfo(
            1,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            protocol,
            new SortedSet<string> { "1.0" }));

        return map;
    }

    private static IReadOnlyDictionary<string, TypeHistory> BuildTypes(string json) =>
        HistoryBuilder.Build(BuildCatalog(json));

    private static ProtocolRepository CreateRepository(ProtocolCatalog map) =>
        new(new ProtocolRange(1, 1), map, HistoryBuilder.Build(map));
}
