using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using McFacts.Cli;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;
using Protodef;
using Protodef.Primitive;
using TruePath;

namespace McFacts.Tests;

public class CliContractTests
{
    private static readonly string MissingCheckout =
        Path.Combine(Path.GetTempPath(), "mcfacts-missing-checkout", Guid.NewGuid().ToString("N"));

    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void HelpGoesToStdoutWithExitZero()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["--help"], output, error);

        Assert.Equal(CliApplication.Ok, exitCode);
        Assert.Contains("--data", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("packets", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void MissingCommandGoesToStdout()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run([], output, error);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
        Assert.Contains("Required command was not provided.", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("--data", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void UsageGoesToStdoutAndErrorsToStderrOnWrongInvocation()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["no-such-command"], output, error);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
        Assert.Contains("--data", output.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(string.Empty, error.ToString());
    }

    [Fact]
    public void NonIntegerOptionIsReportedPlainly()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["ids", "--pv", "abc", "--data", MissingCheckout], output, error);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
        Assert.Contains("Invalid option '--pv': expected an integer, got 'abc'.", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, output.ToString());
    }

    [Fact]
    public void MissingDataConfigurationIsInvalidArguments()
    {
        var option = new Option<string?>("--data");
        var root = new RootCommand { option };
        var parseResult = root.Parse([]);
        var resolver = new DataRootResolver(option, () => null);

        var exception = Assert.Throws<InvalidOptionValueException>(() => resolver.Get(parseResult));

        Assert.Contains("--data", exception.Message, StringComparison.Ordinal);
        Assert.Contains(DataRoot.RootEnvironmentVariable, exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void IdsRejectsPacketIdTogetherWithProtocolVersion()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(
            ["ids", "play.toClient.teams", "--pv", "775", "--data", MissingCheckout], output, error);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
        Assert.Contains("not both", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateHelpDoesNotAdvertiseFormat()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["validate", "--help"], output, error);

        Assert.Equal(CliApplication.Ok, exitCode);
        Assert.DoesNotContain("--format", output.ToString(), StringComparison.Ordinal);
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public void CompositionHelpMentionsProtoDefKindsAndNamedTypes()
    {
        var root = CliApplication.BuildCommandTree(out _);
        var composition = root.Subcommands.Single(command => command.Name == "composition");

        Assert.Contains("ProtoDef kinds", composition.Description, StringComparison.Ordinal);
        Assert.Contains("named type ids", composition.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void IdsOutsideRequestedRangeIsInvalidArgument()
    {
        using var checkout = new CheckoutFixture().WithPcVersions(735, "1.16.2");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["ids", "--pv", "800", "--data", checkout.Root], output, error);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
        Assert.Contains("--pv", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void IdsForProtocolMissingFromCatalogueIsNotFound()
    {
        using var checkout = new CheckoutFixture().WithPcVersions(735, "1.16.2");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = CliApplication.Run(["ids", "--pv", "740", "--data", checkout.Root], output, error);

        Assert.Equal(CliApplication.NotFound, exitCode);
        Assert.Contains("No data for protocol 740", error.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewestEntityProtocolSkipsProtocolsWithoutRegistry()
    {
        var catalog = new ProtocolCatalog();
        catalog.Protocols[775] = ProtocolInfo(775, withEntities: true);
        catalog.Protocols[777] = ProtocolInfo(777, withEntities: false);

        Assert.Equal(775, CliCommands.NewestEntityProtocol(catalog));
    }

    [Fact]
    public void NewestEntityProtocolWithoutRegistryIsNotFound()
    {
        var catalog = new ProtocolCatalog();
        catalog.Protocols[777] = ProtocolInfo(777, withEntities: false);

        var exception = Assert.Throws<ProtocolNotFoundException>(
            () => CliCommands.NewestEntityProtocol(catalog));

        Assert.Equal(CliApplication.NotFound, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void ValidationMessageCarriesEveryProblemOnce()
    {
        var result = new ProtocolValidationResult(3, ["first problem", "second problem"]);

        var message = CliCommands.ValidationMessage(result);

        Assert.Equal(1, Occurrences(message, "first problem"));
        Assert.Equal(1, Occurrences(message, "second problem"));
        Assert.Contains("2 problem(s) in 3 protocol file(s)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", message, StringComparison.Ordinal);
    }

    [Fact]
    public void StatsSkipsEmptyNamespaces()
    {
        var stats = new ProtocolQueryService(new StatsRepository()).GetStats();

        Assert.DoesNotContain(stats.ByNamespace, entry => entry.Total == 0);
        Assert.Contains(stats.ByNamespace, entry => entry.Ns == "play.toClient");
    }

    [Fact]
    public void VersionWithoutDataReportsNotConfiguredAndExitsZero()
    {
        var option = new Option<string?>("--data");
        var root = new RootCommand { option };
        var resolver = new DataRootResolver(option, () => null);
        using var output = new StringWriter();

        var exitCode = CliCommands.Version(resolver, root.Parse([]), output);

        Assert.Equal(CliApplication.Ok, exitCode);
        Assert.Contains(
            "data: not configured (--data or MCFACTS_DATA)",
            output.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VersionWithBrokenDataReportsUnavailableAndExitsZero()
    {
        var option = new Option<string?>("--data");
        var root = new RootCommand { option };
        var resolver = new DataRootResolver(option, () => null);
        using var output = new StringWriter();

        var exitCode = CliCommands.Version(resolver, root.Parse(["--data", MissingCheckout]), output);

        Assert.Equal(CliApplication.Ok, exitCode);
        Assert.Contains("data: unavailable (", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("does not exist", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ResolverReturnsADifferentRootForEachDataValue()
    {
        using var first = new CheckoutFixture();
        using var second = new CheckoutFixture();
        var option = new Option<string?>("--data");
        var root = new RootCommand { option };
        var resolver = new DataRootResolver(option, () => null);

        var firstRoot = resolver.Get(root.Parse(["--data", first.Root]));
        var secondRoot = resolver.Get(root.Parse(["--data", second.Root]));

        Assert.Equal(Path.GetFullPath(first.Root), firstRoot.CheckoutRoot.Value);
        Assert.Equal(Path.GetFullPath(second.Root), secondRoot.CheckoutRoot.Value);
        Assert.NotEqual(firstRoot.DataPath.Value, secondRoot.DataPath.Value);
    }

    [Fact]
    public void ResolverResolvesRelativePathAgainstTheDirectoryItIsGiven()
    {
        using var checkout = new CheckoutFixture();
        var parent = Path.GetDirectoryName(checkout.Root)!;
        var option = new Option<string?>("--data");
        var root = new RootCommand { option };
        var resolver = new DataRootResolver(option, () => null, () => parent);

        var resolved = resolver.Get(root.Parse(["--data", Path.GetFileName(checkout.Root)]));

        Assert.Equal(Path.GetFullPath(checkout.Root), resolved.CheckoutRoot.Value);
    }

    [Fact]
    public void TwoRunsWithDifferentDataSeeDifferentCheckouts()
    {
        using var first = new CheckoutFixture().WithPcVersions(735, "1.16.2");
        using var second = new CheckoutFixture().WithPcVersions(740, "1.16.3");

        var firstOutput = RunCapturingOutput(["versions", "--data", first.Root]);
        var secondOutput = RunCapturingOutput(["versions", "--data", second.Root]);

        Assert.Contains("735", firstOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("740", firstOutput, StringComparison.Ordinal);
        Assert.Contains("740", secondOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("735", secondOutput, StringComparison.Ordinal);
    }

    private static string RunCapturingOutput(string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(CliApplication.Ok, CliApplication.Run(args, output, error));

        return output.ToString();
    }

    [Fact]
    public void DataFolderThatIsAFileIsADataError()
    {
        var root = Path.Combine(Path.GetTempPath(), "mcfacts-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "data"), "not a folder");

        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();

            var exitCode = CliApplication.Run(["packets", "--data", root], output, error);

            Assert.Equal(CliApplication.LoadError, exitCode);
            Assert.Contains("failed to list the data folder", error.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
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

    private static ProtocolInfo ProtocolInfo(int version, bool withEntities)
    {
        var info = new ProtocolInfo(
            version,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            null,
            new SortedSet<string> { version.ToString() });

        if (withEntities)
            info.EntitySources.Add("pc/test");

        return info;
    }

    private sealed class StatsRepository : IProtocolRepository
    {
        private readonly PacketDefinition _packet;

        public StatsRepository()
        {
            var history = new TypeHistory
            {
                Id = "play.toClient.sample",
                Name = "Sample",
                History = new Dictionary<ProtocolRange, ProtodefType?>
                {
                    [Range] = TypeFactory.Container(("id", new ProtodefVarInt()))
                }
            };

            _packet = new PacketDefinition("play.toClient", "Sample", history);
        }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => [];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() =>
            new()
            {
                ["handshaking.toClient"] = new(),
                ["play.toClient"] = new() { ["sample"] = _packet }
            };

        public PacketDefinition GetPacket(string id) => _packet;

        public PacketDefinition GetPacket(string nameSpace, string name) => _packet;

        public TypeHistory GetTypeHistory(string id) =>
            throw new ProtocolNotFoundException($"No type found with name {id}");

        public bool ContainsPacket(string id) => false;
    }
}
