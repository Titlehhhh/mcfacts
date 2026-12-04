using System;
using System.CommandLine;
using System.Linq;
using McFacts.Cli;
using McFacts.Protocol.Serialization;
using MinecraftData;

namespace McFacts.Tests;

/// <summary>
/// The request rules live in one place: <see cref="CommandContext"/> validates the output
/// format, <see cref="OptionValues"/> validates enumerable values, and both answer with the
/// documented invalid-args code before any data is read.
/// </summary>
public class CommandContextTests
{
    private const string MissingCheckout = @"C:\definitely-not-a-mcfacts-checkout";

    [Fact]
    public void InvalidFormatIsAnInvalidArgumentNotADataError()
    {
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var exception = Assert.Throws<InvalidOptionValueException>(
            () => CommandContext.Create(
                root.Parse(["stats", "--format", "bogus"]),
                dataRoot,
                FormatOption(root)));

        Assert.Contains("Invalid --format value 'bogus'", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void FormatDefaultsToJsonAndIsMarkedAsNotSpecified()
    {
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var context = CommandContext.Create(root.Parse(["stats"]), dataRoot, FormatOption(root));

        Assert.Equal(OutputFormat.Json, context.Format);
        Assert.False(context.FormatSpecified);
    }

    [Theory]
    [InlineData("toon", OutputFormat.Toon)]
    [InlineData("JSON", OutputFormat.Json)]
    [InlineData(" Toon ", OutputFormat.Toon)]
    public void ExplicitFormatIsParsedAndRemembered(string raw, OutputFormat expected)
    {
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var context = CommandContext.Create(
            root.Parse(["stats", "--format", raw]),
            dataRoot,
            FormatOption(root));

        Assert.Equal(expected, context.Format);
        Assert.True(context.FormatSpecified);
    }

    [Theory]
    [InlineData("packet", "packet")]
    [InlineData("TYPE", "type")]
    [InlineData(" shape ", "shape")]
    [InlineData("native", "native")]
    public void UsageKindIsCanonicalAndCaseInsensitive(string raw, string expected) =>
        Assert.Equal(expected, OptionValues.UsageKind(raw));

    [Fact]
    public void MissingKindIsNull()
    {
        Assert.Null(OptionValues.UsageKind(null));
        Assert.Null(OptionValues.UsageKind("  "));
        Assert.Null(OptionValues.ChunkKind(null));
    }

    [Fact]
    public void ChunkKindAcceptsOnlyAllPacketAndType()
    {
        Assert.Equal("all", OptionValues.ChunkKind("all"));
        Assert.Equal("packet", OptionValues.ChunkKind("PACKET"));
        Assert.Equal("type", OptionValues.ChunkKind("type"));

        var exception = Assert.Throws<InvalidOptionValueException>(() => OptionValues.ChunkKind("shape"));
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void InvalidKindIsAnInvalidArgument()
    {
        var exception = Assert.Throws<InvalidOptionValueException>(() => OptionValues.UsageKind("bogus"));

        Assert.Contains("Invalid --kind value 'bogus'", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void NamespaceAndDirectionRequirePvBeforeTheModelIsLoaded()
    {
        // The checkout does not exist: reaching the loader would be a data error (4). The
        // request check comes first, so the answer is a request error (2).
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var context = CommandContext.Create(
            root.Parse(["ids", "--ns", "play", "--data", MissingCheckout]),
            dataRoot,
            FormatOption(root));

        var ns = Assert.Throws<InvalidOptionValueException>(
            () => CliCommands.Ids(context, null, null, "play", null));
        Assert.Contains("--ns requires --pv", ns.Message, StringComparison.Ordinal);

        var direction = Assert.Throws<InvalidOptionValueException>(
            () => CliCommands.Ids(context, null, null, null, "toClient"));
        Assert.Contains("--direction requires --pv", direction.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void IdsRequiresAnIdOrPvBeforeTheModelIsLoaded()
    {
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var context = CommandContext.Create(
            root.Parse(["ids", "--data", MissingCheckout]),
            dataRoot,
            FormatOption(root));

        var exception = Assert.Throws<InvalidOptionValueException>(
            () => CliCommands.Ids(context, null, null, null, null));

        Assert.Contains("requires a packet id or --pv", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void ValidateRejectsExplicitFormatBeforeReadingData()
    {
        // The checkout does not exist; the --format check must fire first, so the answer is a
        // request error (2), not a load error (4).
        var root = CliApplication.BuildCommandTree(out var dataRoot);

        var context = CommandContext.Create(
            root.Parse(["validate", "--format", "json", "--data", MissingCheckout]),
            dataRoot,
            FormatOption(root));

        var exception = Assert.Throws<InvalidOptionValueException>(() => CliCommands.Validate(context));

        Assert.Contains("does not accept --format", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void GraphExposesExcludeTypesAndNotIncludeTypes()
    {
        var root = CliApplication.BuildCommandTree(out _);
        var graph = root.Subcommands.Single(command => command.Name == "graph");

        Assert.Contains(graph.Options, option => option.Name == "--exclude-types");
        Assert.DoesNotContain(graph.Options, option => option.Name == "--include-types");
    }

    [Fact]
    public void RootHasExactlyOneVersionOption()
    {
        var root = CliApplication.BuildCommandTree(out _);
        var versions = root.Options.Where(option => option.Name == "--version").ToArray();

        var version = Assert.Single(versions);
        Assert.False(version is VersionOption);
        Assert.IsType<Option<bool>>(version);
        Assert.NotNull(version.Action);
    }

    private static Option<string?> FormatOption(RootCommand root) =>
        (Option<string?>?)root.Options.Single(option => option.Name == "--format")
        ?? throw new InvalidOperationException("the root command has no --format option");
}
