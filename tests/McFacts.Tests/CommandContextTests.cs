using System;
using System.CommandLine;
using System.Linq;
using McFacts.Cli;
using McFacts.Protocol.Serialization;
using MinecraftData;

namespace McFacts.Tests;

public class CommandContextTests
{
    private static readonly string MissingCheckout =
        Path.Combine(Path.GetTempPath(), "mcfacts-missing-checkout", Guid.NewGuid().ToString("N"));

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
    public void ValidateDoesNotAcceptFormat()
    {
        var root = CliApplication.BuildCommandTree(out _);
        var validate = root.Subcommands.Single(command => command.Name == "validate");

        Assert.DoesNotContain(validate.Options, option => option.Name == "--format");
        Assert.NotEmpty(root.Parse(["validate", "--format", "json"]).Errors);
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

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void TopMustBeAPositiveInteger(int value)
    {
        var exception = Assert.Throws<InvalidOptionValueException>(() => OptionValues.Top(value));

        Assert.Contains("--top", exception.Message, StringComparison.Ordinal);
        Assert.Contains($"'{value}'", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void MaxCharsMustBeAPositiveInteger(int value)
    {
        var exception = Assert.Throws<InvalidOptionValueException>(() => OptionValues.MaxChars(value));

        Assert.Contains("--max-chars", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void ProtocolVersionMustBeAPositiveInteger(int value)
    {
        var exception = Assert.Throws<InvalidOptionValueException>(
            () => OptionValues.ProtocolVersion(value));

        Assert.Contains("--pv", exception.Message, StringComparison.Ordinal);
        Assert.Equal(CliApplication.InvalidArguments, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void AbsentNumericOptionsStayNull()
    {
        Assert.Null(OptionValues.Top(null));
        Assert.Null(OptionValues.MaxChars(null));
        Assert.Null(OptionValues.ProtocolVersion(null));
    }

    [Theory]
    [InlineData("usage", "--top", "0")]
    [InlineData("usage", "--top", "-5")]
    [InlineData("chunks", "--max-chars", "-1")]
    [InlineData("ids", "--pv", "-1")]
    [InlineData("entity-types", "--pv", "0")]
    public void NonPositiveNumericOptionsFailWithInvalidArgumentsBeforeReadingData(
        string command,
        string option,
        string value)
    {
        var exitCode = CliApplication.Run([command, option, value, "--data", MissingCheckout]);

        Assert.Equal(CliApplication.InvalidArguments, exitCode);
    }

    private static Option<string?> FormatOption(RootCommand root) =>
        (Option<string?>?)root.Options.Single(option => option.Name == "--format")
        ?? throw new InvalidOperationException("the root command has no --format option");
}
