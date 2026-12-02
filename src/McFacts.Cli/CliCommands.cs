using System;
using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using McFacts.Protocol.Graph;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Rag;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;
using MinecraftData;

namespace McFacts.Cli;

/// <summary>
/// The behaviour of every command. Each handler validates its own options,
/// resolves the data checkout from the global <c>--data</c> option and writes
/// the payload to stdout.
/// </summary>
internal sealed class CliCommands
{
    private const int DefaultMaxTextChars = 900;

    private static readonly string[] UsageKinds = ["packet", "type", "shape", "native"];
    private static readonly string[] ChunkKinds = ["all", "packet", "type"];

    private readonly Option<string?> _data;
    private readonly Option<string?> _format;

    internal CliCommands(Option<string?> data, Option<string?> format)
    {
        _data = data;
        _format = format;
    }

    internal async Task<int> Packets(ParseResult parseResult, Option<string?> filter)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetPackets(parseResult.GetValue(filter)), CliJsonContext.Default.StringArrayMap, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Types(ParseResult parseResult, Option<string?> filter)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetTypes(parseResult.GetValue(filter)), CliJsonContext.Default.StringArray, format);
        return CliApplication.Ok;
    }

    internal async Task<int> NativeTypes(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetNativeTypes(), CliJsonContext.Default.StringArray, format);
        return CliApplication.Ok;
    }

    internal async Task<int> TypesByKind(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetTypesByKind(), CliJsonContext.Default.StringArrayMap, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Usage(ParseResult parseResult, Option<int?> top, Option<string?> kindOption)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        if (!TryResolveKind(parseResult, kindOption, UsageKinds, out var kind, out var kindError))
            return ReportInvalidValue(kindError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var usage = new ProtocolUsageQueries(await LoadRepositoryAsync());
        Write(usage.GetUsage(parseResult.GetValue(top), kind), CliJsonContext.Default.UsageSummaryArray, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Users(ParseResult parseResult, Argument<string> idArgument)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var usage = new ProtocolUsageQueries(await LoadRepositoryAsync());
        Write(usage.GetUsers(parseResult.GetRequiredValue(idArgument)), CliJsonContext.Default.UsageRecordArray, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Dependencies(ParseResult parseResult, Argument<string> idArgument)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var usage = new ProtocolUsageQueries(await LoadRepositoryAsync());
        Write(usage.GetDependencies(parseResult.GetRequiredValue(idArgument)), CliJsonContext.Default.DependencyResult, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Packet(ParseResult parseResult, Argument<string> idArgument)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        WriteSchema(query.GetPacketSchema(parseResult.GetRequiredValue(idArgument), format));
        return CliApplication.Ok;
    }

    internal async Task<int> Type(ParseResult parseResult, Argument<string> idArgument)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        WriteSchema(query.GetTypeSchema(parseResult.GetRequiredValue(idArgument), format));
        return CliApplication.Ok;
    }

    internal async Task<int> Composition(ParseResult parseResult, Argument<string> idArgument)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetPacketComposition(parseResult.GetRequiredValue(idArgument)), CliJsonContext.Default.StringArray, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Ids(
        ParseResult parseResult,
        Argument<string?> idArgument,
        Option<int?> pvOption,
        Option<string?> nsOption,
        Option<string?> directionOption)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());

        var protocolVersion = parseResult.GetValue(pvOption);
        if (protocolVersion is not null)
        {
            Write(
                query.GetPacketIdMap(
                    protocolVersion.Value,
                    parseResult.GetValue(nsOption),
                    parseResult.GetValue(directionOption)),
                CliJsonContext.Default.PacketIdMapResult,
                format);
            return CliApplication.Ok;
        }

        var id = parseResult.GetValue(idArgument);
        if (string.IsNullOrWhiteSpace(id))
        {
            Console.Error.WriteLine("Command 'ids' requires a packet id or --pv.");
            return CliApplication.InvalidArguments;
        }

        Write(query.GetPacketIds(id), CliJsonContext.Default.PacketIdsResult, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Chunks(
        ParseResult parseResult,
        Option<string?> kindOption,
        Option<string?> filter,
        Option<int?> maxCharsOption)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        if (!TryResolveKind(parseResult, kindOption, ChunkKinds, out var kind, out var kindError))
            return ReportInvalidValue(kindError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var chunker = new ProtocolRagChunker(
            await LoadRepositoryAsync(),
            options: new ProtocolRagChunkOptions(
                MaxTextChars: parseResult.GetValue(maxCharsOption) ?? DefaultMaxTextChars));

        Write(chunker.BuildChunks(kind ?? "all", parseResult.GetValue(filter)), CliJsonContext.Default.ProtocolRagChunkSet, format);
        return CliApplication.Ok;
    }

    /// <summary>
    /// The <c>--version</c> payload: the tool version plus a one-line description of the data
    /// checkout. The data line is best effort: an unconfigured or broken checkout still exits 0
    /// and says why, so the tool version is always readable.
    /// </summary>
    internal async Task<int> Version(ParseResult parseResult)
    {
        Console.Out.WriteLine($"mcfacts {CliApplication.InformationalVersion}");

        var dataRoot = parseResult.GetValue(_data);
        if (string.IsNullOrWhiteSpace(dataRoot) &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(MinecraftPaths.RootEnvironmentVariable)))
        {
            Console.Out.WriteLine("data: not configured (--data or MCFACTS_DATA)");
            return CliApplication.Ok;
        }

        try
        {
            MinecraftPaths.UseDataRoot(dataRoot);
            var summary = await ProtocolDataLoader.SummarizeAsync(new ProtocolDataOptions());
            Console.Out.WriteLine(
                $"data {summary.MinecraftVersion} (pv {summary.ProtocolVersion}), " +
                $"{summary.ProtocolCount} protocols, fingerprint {summary.Fingerprint}");
        }
        catch (Exception exception)
        {
            Console.Out.WriteLine($"data: unavailable ({Describe(exception)})");
        }

        return CliApplication.Ok;
    }

    private static string Describe(Exception exception)
    {
        var message = exception.Message;
        if (string.IsNullOrWhiteSpace(message))
            return exception.GetType().Name;

        var newline = message.IndexOfAny(['\r', '\n']);
        return (newline < 0 ? message : message[..newline]).Trim();
    }

    internal async Task<int> Stats(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetStats(), CliJsonContext.Default.ProtocolStats, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Validate(ParseResult parseResult)
    {
        // `validate` writes no payload, but --format is global: reject a bad value here like
        // every other command does instead of silently ignoring it.
        if (!TryResolveFormat(parseResult, out _, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        // `validate` has no payload: every line it writes is a diagnostic, so all of them go to
        // stderr and stdout stays empty.
        var result = await ProtocolDataLoader.ValidateAsync(new ProtocolDataOptions());

        if (result.Problems.Count == 0)
        {
            Console.Error.WriteLine(
                $"ok: {result.ProtocolFileCount} protocol file(s) checked, no problems");
            return CliApplication.Ok;
        }

        foreach (var problem in result.Problems)
            Console.Error.WriteLine(problem);

        Console.Error.WriteLine(
            $"{result.Problems.Count} problem(s) in {result.ProtocolFileCount} protocol file(s)");
        return CliApplication.ValidationFailed;
    }

    internal async Task<int> Versions(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        // `versions` is answered from the version catalogue alone: no protocol.json parsing,
        // no ProtocolMap, no histories, no repository.
        var options = new ProtocolDataOptions();
        var catalog = await ProtocolDataLoader.LoadCatalogAsync(options);
        var query = new ProtocolCatalogQueryService(
            catalog,
            new ProtocolRange(options.FromProtocol, options.ToProtocol));
        Write(query.GetVersions(), CliJsonContext.Default.ProtocolVersionsResult, format);
        return CliApplication.Ok;
    }

    internal async Task<int> EntityTypes(
        ParseResult parseResult,
        Option<int?> pvOption,
        Option<string?> filter)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var protocolVersion = parseResult.GetValue(pvOption) ?? new ProtocolDataOptions().ToProtocol;
        Write(await EntityTypeLoader.LoadAsync(protocolVersion, parseResult.GetValue(filter)), CliJsonContext.Default.EntityTypesResult, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Order(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var query = new ProtocolQueryService(await LoadRepositoryAsync());
        Write(query.GetBuildOrder(), CliJsonContext.Default.BuildOrderResult, format);
        return CliApplication.Ok;
    }

    internal async Task<int> Graph(
        ParseResult parseResult,
        Option<string?> nsOption,
        Option<string?> directionOption,
        Option<bool> includeTypesOption)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var graph = new ProtocolGraphBuilder(await LoadRepositoryAsync()).Build(
            parseResult.GetValue(nsOption),
            parseResult.GetValue(directionOption),
            parseResult.GetValue(includeTypesOption));

        Write(graph, CliJsonContext.Default.ProtocolGraph, format);
        return CliApplication.Ok;
    }

    internal async Task<int> BuildCache(ParseResult parseResult)
    {
        if (!TryResolveFormat(parseResult, out var format, out var formatError))
            return ReportInvalidValue(formatError);

        MinecraftPaths.UseDataRoot(parseResult.GetValue(_data));

        var result = await ProtocolDataLoader.BuildModelCacheAsync(new ProtocolDataOptions());
        Write(result, CliJsonContext.Default.ModelCacheBuildResult, format);
        return CliApplication.Ok;
    }

    private static Task<IProtocolRepository> LoadRepositoryAsync() =>
        ProtocolDataLoader.LoadRepositoryAsync(new ProtocolDataOptions());

    private bool TryResolveFormat(ParseResult parseResult, out OutputFormat format, out string error)
    {
        var raw = parseResult.GetValue(_format);
        if (string.IsNullOrWhiteSpace(raw))
        {
            format = OutputFormat.Json;
            error = string.Empty;
            return true;
        }

        if (OutputFormatParser.TryParse(raw, out format))
        {
            error = string.Empty;
            return true;
        }

        error = $"Invalid format '{raw}'. Valid values: json, toon.";
        return false;
    }

    private static bool TryResolveKind(
        ParseResult parseResult,
        Option<string?> kindOption,
        string[] allowed,
        out string? kind,
        out string error)
    {
        var raw = parseResult.GetValue(kindOption);
        if (string.IsNullOrWhiteSpace(raw))
        {
            kind = null;
            error = string.Empty;
            return true;
        }

        foreach (var candidate in allowed)
        {
            if (!string.Equals(candidate, raw.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            kind = candidate;
            error = string.Empty;
            return true;
        }

        kind = null;
        error = $"Invalid --kind value '{raw}'. Valid values: {string.Join(", ", allowed)}.";
        return false;
    }

    private static int ReportInvalidValue(string message)
    {
        Console.Error.WriteLine(message);
        return CliApplication.InvalidFormat;
    }

    private static void WriteSchema(SchemaResult result)
    {
        // The schema is already rendered in the requested format; re-serializing the whole
        // SchemaResult record would bury it as a triple escaped-string-inside-JSON payload
        // (the record keeps Json/Toon copies for the REST endpoints, not for the terminal).
        Console.Out.WriteLine($"Id: {result.Id}");
        Console.Out.WriteLine($"Name: {result.Name}");
        Console.Out.WriteLine($"ComplexityScore: {result.ComplexityScore}");
        Console.Out.WriteLine($"Tier: {result.Tier}");
        Console.Out.WriteLine();
        Console.Out.WriteLine(result.Schema);
    }

    private static void Write<T>(T value, JsonTypeInfo<T> typeInfo, OutputFormat format)
    {
        var json = JsonSerializer.SerializeToNode(value, typeInfo)!;
        var text = ProtocolSchemaSerializer.Serialize(json, format);
        Console.Out.WriteLine(text);
    }
}
