using System;
using McFacts.Protocol.Graph;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Rag;
using MinecraftData;
using ProtoCore;

namespace McFacts.Cli;

/// <summary>
/// The behaviour of every command. Each handler receives the run context and the option values
/// already parsed; validation of those values lives in <see cref="CommandContext"/> and
/// <see cref="OptionValues"/>, not here.
/// </summary>
internal static class CliCommands
{
    private const int DefaultMaxTextChars = 900;

    internal static int Packets(CommandContext context, string? filter)
    {
        context.Write(context.Queries.GetPackets(filter), CliJsonContext.Default.StringArrayMap);
        return CliApplication.Ok;
    }

    internal static int Types(CommandContext context, string? filter)
    {
        context.Write(context.Queries.GetTypes(filter), CliJsonContext.Default.StringArray);
        return CliApplication.Ok;
    }

    internal static int NativeTypes(CommandContext context)
    {
        context.Write(context.Queries.GetNativeTypes(), CliJsonContext.Default.StringArray);
        return CliApplication.Ok;
    }

    internal static int TypesByKind(CommandContext context)
    {
        context.Write(context.Queries.GetTypesByKind(), CliJsonContext.Default.StringArrayMap);
        return CliApplication.Ok;
    }

    internal static int Usage(CommandContext context, int? top, string? kind)
    {
        context.Write(context.Usage.GetUsage(top, kind), CliJsonContext.Default.UsageSummaryArray);
        return CliApplication.Ok;
    }

    internal static int Users(CommandContext context, string id)
    {
        context.Write(context.Usage.GetUsers(id), CliJsonContext.Default.UsageRecordArray);
        return CliApplication.Ok;
    }

    internal static int Dependencies(CommandContext context, string id)
    {
        context.Write(context.Usage.GetDependencies(id), CliJsonContext.Default.DependencyResult);
        return CliApplication.Ok;
    }

    internal static int Packet(CommandContext context, string id)
    {
        WriteSchema(context.Queries.GetPacketSchema(id, context.Format));
        return CliApplication.Ok;
    }

    internal static int Type(CommandContext context, string id)
    {
        WriteSchema(context.Queries.GetTypeSchema(id, context.Format));
        return CliApplication.Ok;
    }

    internal static int Composition(CommandContext context, string id)
    {
        context.Write(context.Queries.GetPacketComposition(id), CliJsonContext.Default.StringArray);
        return CliApplication.Ok;
    }

    internal static int Ids(
        CommandContext context,
        string? id,
        int? protocolVersion,
        string? ns,
        string? direction)
    {
        // The request is checked before the model is loaded: a malformed invocation must not
        // pay for parsing every protocol.json.
        if (protocolVersion is null)
        {
            if (!string.IsNullOrWhiteSpace(ns))
                throw new InvalidOptionValueException("--ns requires --pv.");

            if (!string.IsNullOrWhiteSpace(direction))
                throw new InvalidOptionValueException("--direction requires --pv.");

            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidOptionValueException(
                    "Command 'ids' requires a packet id or --pv.");
        }

        if (protocolVersion is not null)
        {
            context.Write(
                context.Queries.GetPacketIdMap(protocolVersion.Value, ns, direction),
                CliJsonContext.Default.PacketIdMapResult);
            return CliApplication.Ok;
        }

        context.Write(context.Queries.GetPacketIds(id!), CliJsonContext.Default.PacketIdsResult);
        return CliApplication.Ok;
    }

    internal static int Chunks(CommandContext context, string? kind, string? filter, int? maxChars)
    {
        var chunker = new ProtocolRagChunker(
            context.Repository,
            options: new ProtocolRagChunkOptions(MaxTextChars: maxChars ?? DefaultMaxTextChars));

        context.Write(
            chunker.BuildChunks(kind ?? "all", filter),
            CliJsonContext.Default.ProtocolRagChunkSet);
        return CliApplication.Ok;
    }

    internal static int Stats(CommandContext context)
    {
        context.Write(context.Queries.GetStats(), CliJsonContext.Default.ProtocolStats);
        return CliApplication.Ok;
    }

    internal static int Validate(CommandContext context)
    {
        // `validate` has no payload: every line it writes is a diagnostic, so a --format value is
        // a request error rather than something to ignore.
        if (context.FormatSpecified)
            throw new InvalidOptionValueException(
                "Command 'validate' does not accept --format: it writes diagnostics, not a payload.");

        // stdout stays empty; the diagnostics go to stderr.
        var result = ProtocolDataLoader.Validate(context.Options, context.DataRoot);

        if (result.Problems.Count == 0)
        {
            Console.Error.WriteLine(
                $"ok: {result.ProtocolFileCount} protocol file(s) checked, no problems");
            return CliApplication.Ok;
        }

        foreach (var problem in result.Problems)
            Console.Error.WriteLine(problem);

        throw new ProtocolValidationException(
            $"{result.Problems.Count} problem(s) in {result.ProtocolFileCount} protocol file(s)");
    }

    internal static int Versions(CommandContext context)
    {
        // `versions` is answered from the version catalogue alone: no protocol.json parsing,
        // no ProtocolMap, no histories, no repository.
        context.Write(context.CatalogQueries.GetVersions(), CliJsonContext.Default.ProtocolVersionsResult);
        return CliApplication.Ok;
    }

    internal static int EntityTypes(CommandContext context, int? protocolVersion, string? filter)
    {
        var protocol = protocolVersion ?? context.Options.ToProtocol;
        var catalog = ProtocolCatalog.Create(context.DataRoot, protocol, protocol);
        context.Write(
            EntityTypeLoader.Load(catalog, context.DataRoot, protocol, filter),
            CliJsonContext.Default.EntityTypesResult);
        return CliApplication.Ok;
    }

    internal static int Order(CommandContext context)
    {
        context.Write(context.Queries.GetBuildOrder(), CliJsonContext.Default.BuildOrderResult);
        return CliApplication.Ok;
    }

    internal static int Graph(
        CommandContext context,
        string? ns,
        string? direction,
        bool excludeTypes)
    {
        var graph = new ProtocolGraphBuilder(context.Repository).Build(ns, direction, !excludeTypes);
        context.Write(graph, CliJsonContext.Default.ProtocolGraph);
        return CliApplication.Ok;
    }

    internal static int BuildCache(CommandContext context)
    {
        context.Write(
            ProtocolDataLoader.BuildModelCache(context.Options, context.DataRoot),
            CliJsonContext.Default.ModelCacheBuildResult);
        return CliApplication.Ok;
    }

    /// <summary>
    /// The <c>--version</c> payload: the tool version plus a one-line description of the data
    /// checkout. The data line is best effort: an unconfigured or broken checkout still exits 0
    /// and says why, so the tool version is always readable.
    /// </summary>
    internal static int Version(string? dataRootArgument)
    {
        Console.Out.WriteLine($"mcfacts {CliApplication.InformationalVersion}");

        var fromEnvironment = Environment.GetEnvironmentVariable(DataRoot.RootEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(dataRootArgument) && string.IsNullOrWhiteSpace(fromEnvironment))
        {
            Console.Out.WriteLine("data: not configured (--data or MCFACTS_DATA)");
            return CliApplication.Ok;
        }

        try
        {
            var resolved = DataRoot.Resolve(dataRootArgument, fromEnvironment);
            var summary = ProtocolDataLoader.Summarize(new ProtocolDataOptions(), resolved);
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

    private static void WriteSchema(SchemaResult result)
    {
        // The schema is already rendered in the requested format; re-serializing the whole
        // SchemaResult record would bury it as a triple escaped-string-inside-JSON payload.
        Console.Out.WriteLine($"Id: {result.Id}");
        Console.Out.WriteLine($"Name: {result.Name}");
        Console.Out.WriteLine($"ComplexityScore: {result.ComplexityScore}");
        Console.Out.WriteLine($"Tier: {result.Tier}");
        Console.Out.WriteLine();
        Console.Out.WriteLine(result.Schema);
    }
}
