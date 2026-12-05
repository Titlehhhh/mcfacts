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

internal sealed class CommandContext
{
    private readonly ParseResult _parseResult;
    private readonly DataRootResolver _dataRoots;
    private readonly TextWriter _output;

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
        bool formatSpecified,
        TextWriter output,
        TextWriter error)
    {
        _parseResult = parseResult;
        _dataRoots = dataRoots;
        Format = format;
        FormatSpecified = formatSpecified;
        _output = output;
        Error = error;
    }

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
        var invocation = parseResult.InvocationConfiguration;
        var output = invocation.Output ?? Console.Out;
        var error = invocation.Error ?? Console.Error;

        return new CommandContext(parseResult, dataRoots, format, specified, output, error);
    }

    internal OutputFormat Format { get; }

    internal bool FormatSpecified { get; }

    internal TextWriter Output => _output;

    internal TextWriter Error { get; }

    internal ProtocolDataOptions Options { get; } =
        new(MaxDegreeOfParallelism: Environment.ProcessorCount);

    internal DataRoot DataRoot => _dataRoot ??= _dataRoots.Get(_parseResult);

    internal IProtocolRepository Repository =>
        _repository ??= ProtocolDataLoader.LoadRepository(Options, DataRoot);

    internal ProtocolCatalog Catalog =>
        _catalog ??= ProtocolLoader.LoadCatalog(
            DataRoot, Options.FromProtocol, Options.ToProtocol);

    internal ProtocolQueryService Queries => _queries ??= new ProtocolQueryService(Repository);

    internal ProtocolUsageQueries Usage => _usage ??= new ProtocolUsageQueries(Repository);

    internal ProtocolCatalogQueryService CatalogQueries => _catalogQueries ??=
        new ProtocolCatalogQueryService(
            Catalog,
            new ProtocolRange(Options.FromProtocol, Options.ToProtocol));

    internal void Write<T>(T value, JsonTypeInfo<T> typeInfo) =>
        Write(JsonSerializer.SerializeToNode(value, typeInfo)!);

    internal void Write(JsonNode json) => WriteText(ProtocolSchemaSerializer.Serialize(json, Format));

    internal void WriteText(string text) => _output.WriteLine(text);
}
