using System;
using System.IO;
using System.Linq;
using McFacts.Cli;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;
using MinecraftData;

namespace McFacts.Tests;

[Collection(ProcessGlobalsCollection.Name)]
public class EnvironmentIsolationTests
{
    private const string FirstProtocol = """
        {
          "play": {
            "toClient": {
              "types": {
                "alpha": "u8",
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "alpha" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "alpha": "alpha" } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    private const string SecondProtocol = """
        {
          "play": {
            "toClient": {
              "types": {
                "beta": "u16",
                "packet": [
                  "container",
                  [
                    { "name": "name", "type": ["mapper", { "type": "varint", "mappings": { "0x00": "beta" } }] },
                    { "name": "params", "type": ["switch", { "compareTo": "name", "fields": { "beta": "beta" } }] }
                  ]
                ]
              }
            }
          }
        }
        """;

    [Fact]
    public void LoadErrorsGoToTheProvidedWriterAndNotToTheConsole()
    {
        using var checkout = new CheckoutFixture()
            .WithPcVersions(735, "1.16.2", "1.16.3")
            .WithProtocol("1.16.2", "{ not json")
            .WithProtocol("1.16.3", "[ still not json");

        using var output = new StringWriter();
        using var error = new StringWriter();
        using var consoleError = new StringWriter();
        int exitCode;
        var previous = Console.Error;

        try
        {
            Console.SetError(consoleError);
            exitCode = CliApplication.Run(["packets", "--data", checkout.Root], output, error);
        }
        finally
        {
            Console.SetError(previous);
        }

        var diagnostics = error.ToString();

        Assert.Equal(CliApplication.LoadError, exitCode);
        Assert.Equal(string.Empty, consoleError.ToString());
        Assert.Contains("1.16.2", diagnostics, StringComparison.Ordinal);
        Assert.Contains("1.16.3", diagnostics, StringComparison.Ordinal);
        Assert.Equal(2, Occurrences(diagnostics, "Deserialize error in protocol"));
    }

    [Fact]
    public void SingleThreadedLoadMatchesParallelLoad()
    {
        using var checkout = new CheckoutFixture()
            .WithPcVersions(735, "1.16.2", "1.16.3")
            .WithProtocol("1.16.2", FirstProtocol)
            .WithProtocol("1.16.3", SecondProtocol);

        var dataRoot = DataRoot.Resolve(checkout.Root, null);

        var singleThreaded = ProtocolDataLoader.LoadRepository(
            new ProtocolDataOptions(MaxDegreeOfParallelism: 1), dataRoot);
        var parallel = ProtocolDataLoader.LoadRepository(
            new ProtocolDataOptions(MaxDegreeOfParallelism: 8), dataRoot);

        Assert.Equal(singleThreaded.GetSupportedProtocols(), parallel.GetSupportedProtocols());
        Assert.Equal(singleThreaded.GetTypes().ToArray(), parallel.GetTypes().ToArray());
        Assert.Equal(
            singleThreaded.GetPackets().Keys.ToArray(),
            parallel.GetPackets().Keys.ToArray());

        var singleThreadedQueries = new ProtocolQueryService(singleThreaded);
        var parallelQueries = new ProtocolQueryService(parallel);

        foreach (var (ns, packets) in singleThreaded.GetPackets())
        {
            Assert.Equal(
                singleThreadedQueries.GetPackets()[ns],
                parallelQueries.GetPackets()[ns]);

            foreach (var name in packets.Keys)
                Assert.Equal(
                    singleThreadedQueries.GetPacketSchema($"{ns}.{name}", OutputFormat.Json).Schema,
                    parallelQueries.GetPacketSchema($"{ns}.{name}", OutputFormat.Json).Schema);
        }
    }

    private static int Occurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
