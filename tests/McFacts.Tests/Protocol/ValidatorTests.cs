using System.Collections.Generic;
using System.IO;
using MinecraftData;
using ProtoCore;
using Protodef;
using TruePath;

namespace McFacts.Tests;

public class ValidatorTests
{
    [Fact]
    public void NonContainerPacketIsReportedAsAnUnexpectedShape()
    {
        const string protocolJson = """
            { "play": { "toClient": { "types": { "packet": "u8" } } } }
            """;

        var problems = Validate(protocolJson);

        var problem = Assert.Single(problems);
        Assert.Contains("unexpected shape", problem, StringComparison.Ordinal);
        Assert.Contains("play.toClient", problem, StringComparison.Ordinal);
        Assert.Contains("ProtodefNumericType", problem, StringComparison.Ordinal);
        Assert.DoesNotContain("NullReferenceException", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingParamsSwitchIsReportedAsAnUnexpectedShape()
    {
        const string protocolJson = """
            {
              "play": {
                "toClient": {
                  "types": {
                    "packet": [
                      "container",
                      [
                        { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha" } }] }
                      ]
                    ]
                  }
                }
              }
            }
            """;

        var problems = Validate(protocolJson);

        var problem = Assert.Single(problems);
        Assert.Contains("unexpected shape", problem, StringComparison.Ordinal);
        Assert.Contains("packet.params", problem, StringComparison.Ordinal);
        Assert.Contains("missing", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void PacketMissingFromParamsSwitchIsReportedInPlainWords()
    {
        const string protocolJson = """
            {
              "play": {
                "toClient": {
                  "types": {
                    "packet_alpha": "u8",
                    "packet": [
                      "container",
                      [
                        { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha" } }] },
                        { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "beta": "u8" } }] }
                      ]
                    ]
                  }
                }
              }
            }
            """;

        var problems = Validate(protocolJson);

        Assert.Contains(
            problems,
            problem => problem.Contains("packet_alpha", StringComparison.Ordinal)
                       && problem.Contains("missing from the 'params' switch", StringComparison.Ordinal));
        Assert.Contains(
            problems,
            problem => problem.Contains("packet id 0x00", StringComparison.Ordinal)
                       && problem.Contains("'alpha'", StringComparison.Ordinal));
        Assert.DoesNotContain(problems, problem => problem.Contains("does not contain in", StringComparison.Ordinal));
    }

    private static IReadOnlyList<string> Validate(string protocolJson)
    {
        var protocol = ProtodefProtocol.Deserialize(protocolJson);
        using var checkout = new CheckoutFixture();

        var dataRoot = DataRoot.Resolve(checkout.Root, null);
        var info = new ProtocolInfo(
            735,
            AbsolutePath.Create(Path.Combine(checkout.DataPath, "pc", "1.16.2", "protocol.json")),
            protocol,
            new SortedSet<string> { "1.16.2" });

        return ProtocolValidator.FindProblems(protocol, info, dataRoot);
    }
}
