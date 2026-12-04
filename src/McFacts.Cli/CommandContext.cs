using System;
using System.CommandLine;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;
using MinecraftData;
using ProtoCore;

namespace McFacts.Cli;

/// <summary>
/// Everything one invocation needs: the output format, the data checkout, and the protocol
/// services. Created once per run from the parsed command line; every heavy object is built on
/// first use, so <c>versions</c> and <c>validate</c> never pay for the protocol model.
/// </summary>
internal sealed class CommandContext
{
    private readonly ParseResult _parseResult;
    private readonly DataRootResolver _dataRoots;

    private DataRoot? _dataRoot;
    private IProtocolRepository? _repository;
    private ProtocolCatalog? _catalog;
    private ProtocolQueryService? _queries;
    private ProtocolUsageQueries? _usage;
    private ProtocolCatalogQueryService? _catalogQueries;

    private CommandContext(
        ParseResult parseResult,
        DataRootResolver dataRoots,
        OutputFormat format,
        bool formatSpecified)
    {
        _parseResult = parseResult;
        _dataRoots = dataRoots;
        Format = format;
        FormatSpecified = formatSpecified;
    }

    /// <summary>
    /// Validates <c>--format</c> once, at the start of the run, and returns the context every
    /// handler receives. An invalid value is a request error (exit 2), not a data error.
    /// </summary>
    internal static CommandContext Create(
        ParseResult parseResult,
        DataRootResolver dataRoots,
        Option<string?> formatOption)
    {
        var raw = parseResult.GetValue(formatOption);
        if (!OutputFormatParser.TryParse(raw, out var format))
            throw new InvalidOptionValueException(
                $"Invalid --format value '{raw}'. Valid values: json, toon.");

        var specified = parseResult.GetResult(formatOption) is { Implicit: false };

        return new CommandContext(parseResult, dataRoots, format, specified);
    }

    internal OutputFormat Format { get; }

    /// <summary>Whether the user passed <c>--format</c>, as opposed to receiving the default.</summary>
    internal bool FormatSpecified { get; }

    internal ProtocolDataOptions Options { get; } = new();

    internal DataRoot DataRoot => _dataRoot ??= _dataRoots.Get(_parseResult);

    internal IProtocolRepository Repository =>
        _repository ??= ProtocolDataLoader.LoadRepository(Options, DataRoot);

    internal ProtocolCatalog Catalog =>
        _catalog ??= ProtocolDataLoader.LoadCatalog(Options, DataRoot);

    internal ProtocolQueryService Queries => _queries ??= new ProtocolQueryService(Repository);

    internal ProtocolUsageQueries Usage => _usage ??= new ProtocolUsageQueries(Repository);

    internal ProtocolCatalogQueryService CatalogQueries => _catalogQueries ??=
        new ProtocolCatalogQueryService(
            Catalog,
            new ProtocolRange(Options.FromProtocol, Options.ToProtocol));

    internal void Write<T>(T value, JsonTypeInfo<T> typeInfo) =>
        Write(JsonSerializer.SerializeToNode(value, typeInfo)!);

    internal void Write(JsonNode json) => WriteText(ProtocolSchemaSerializer.Serialize(json, Format));

    internal void WriteText(string text) => Console.Out.WriteLine(text);
}

/// <summary>
/// The single rule for enumerated option values: a value outside the allowed set is an invalid
/// argument (exit 2), matched case-insensitively and returned in its canonical spelling.
/// </summary>
internal static class OptionValues
{
    private static readonly string[] UsageKinds = ["packet", "type", "shape", "native"];
    private static readonly string[] ChunkKinds = ["all", "packet", "type"];

    internal static string? UsageKind(string? raw) => Kind(raw, UsageKinds);

    internal static string? ChunkKind(string? raw) => Kind(raw, ChunkKinds);

    private static string? Kind(string? raw, IReadOnlyList<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        foreach (var candidate in allowed)
        {
            if (string.Equals(candidate, raw.Trim(), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        throw new InvalidOptionValueException(
            $"Invalid --kind value '{raw}'. Valid values: {string.Join(", ", allowed)}.");
    }
}
