using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using McFacts.Protocol.Repository;
using ProtoCore;
using Protodef;
using TruePath;

namespace McFacts.Tests;

/// <summary>
/// The repository has one packet-definition cache. <see cref="ProtocolRepository.GetPacket(string,string)"/>
/// and <see cref="ProtocolRepository.GetPackets"/> must hand out the same instances, and the
/// grouped output must follow explicit ordinal order rather than dictionary bucket order.
/// </summary>
public class ProtocolRepositoryTests
{
    private const string ProtocolJson = """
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
          },
          "status": {
            "toClient": {
              "types": {
                "my_void": "void",
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "ping" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "ping": "my_void" } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    [Fact]
    public void GetPacketsAndGetPacketShareTheSameDefinitions()
    {
        var repository = CreateRepository();

        var alpha = repository.GetPacket("play.toClient", "alpha");
        var packets = repository.GetPackets();

        Assert.Same(alpha, packets["play.toClient"]["alpha"]);
        Assert.Same(repository.GetPacket("play.toClient", "beta"), packets["play.toClient"]["beta"]);
        Assert.Same(repository.GetPacket("status.toClient", "ping"), packets["status.toClient"]["ping"]);
        Assert.Equal(alpha.History.Count, packets["play.toClient"]["alpha"].History.Count);
        Assert.Equal(alpha.PacketIds, packets["play.toClient"]["alpha"].PacketIds);
    }

    [Fact]
    public void GetPacketsUsesExplicitOrdinalOrder()
    {
        var packets = CreateRepository().GetPackets();

        Assert.Equal(
            new[] { "play.toClient", "status.toClient" },
            packets.Keys.ToArray());
        Assert.Equal(
            new[] { "alpha", "beta" },
            packets["play.toClient"].Keys.ToArray());
        Assert.Equal(
            new[] { "ping" },
            packets["status.toClient"].Keys.ToArray());
    }

    [Fact]
    public void ParallelCallsReturnTheSameObjectsAndOrder()
    {
        var repository = CreateRepository();
        var expectedOrder = repository.GetPackets().Keys.ToArray();

        Parallel.For(0, 200, _ =>
        {
            var all = repository.GetPackets();
            var alpha = repository.GetPacket("play.toClient", "alpha");

            Assert.Same(alpha, all["play.toClient"]["alpha"]);
            Assert.Equal(expectedOrder, all.Keys.ToArray());
            Assert.Equal(new[] { "alpha", "beta" }, all["play.toClient"].Keys.ToArray());
        });
    }

    private static ProtocolRepository CreateRepository()
    {
        var protocol = ProtodefProtocol.Deserialize(ProtocolJson);
        var map = new ProtocolCatalog();
        map.Protocols.Add(767, new ProtocolInfo(
            767,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            protocol,
            new SortedSet<string> { "1.21" }));

        var types = HistoryBuilder.Build(map);
        return new ProtocolRepository(new ProtocolRange(767, 767), map, types);
    }
}
