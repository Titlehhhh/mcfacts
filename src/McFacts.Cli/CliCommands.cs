using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using McFacts.Protocol.Graph;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Rag;
using MinecraftData;
using ProtoCore;

namespace McFacts.Cli;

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
        top = OptionValues.Top(top);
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
        WriteSchema(context.Queries.GetPacketSchema(id, context.Format), context.Output, context.Error);
        return CliApplication.Ok;
    }

    internal static int Type(CommandContext context, string id)
    {
        WriteSchema(context.Queries.GetTypeSchema(id, context.Format), context.Output, context.Error);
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
        protocolVersion = OptionValues.ProtocolVersion(protocolVersion);

        if (protocolVersion is not null && !string.IsNullOrWhiteSpace(id))
            throw new InvalidOptionValueException(
                "Command 'ids' accepts a packet id or --pv, not both.");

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
            var version = protocolVersion.Value;
            EnsureProtocolAvailable(context, version);
            context.Write(
                context.Queries.GetPacketIdMap(version, ns, direction),
                CliJsonContext.Default.PacketIdMapResult);
            return CliApplication.Ok;
        }

        context.Write(context.Queries.GetPacketIds(id!), CliJsonContext.Default.PacketIdsResult);
        return CliApplication.Ok;
    }

    private static void EnsureProtocolAvailable(CommandContext context, int protocolVersion)
    {
        if (context.Catalog.Protocols.ContainsKey(protocolVersion))
            return;

        var options = context.Options;
        if (protocolVersion < options.FromProtocol || protocolVersion > options.ToProtocol)
        {
            throw new InvalidOptionValueException(
                $"Invalid --pv value '{protocolVersion}'. Expected a protocol version between " +
                $"{options.FromProtocol} and {options.ToProtocol}.");
        }

        throw new ProtocolNotFoundException($"No data for protocol {protocolVersion}.");
    }

    internal static int Chunks(CommandContext context, string? kind, string? filter, int? maxChars)
    {
        maxChars = OptionValues.MaxChars(maxChars);
        var chunker = new ProtocolRagChunker(
            context.Repository,
            options: new ProtocolRagChunkOptions(MaxTextChars: maxChars ?? DefaultMaxTextChars));

        context.Write(
            chunker.BuildChunks(kind ?? ProtocolRagChunker.AllKind, filter),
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
        var result = ProtocolDataLoader.Validate(context.Options, context.DataRoot);

        if (result.Problems.Count == 0)
        {
            context.Error.WriteLine(
                $"ok: {result.ProtocolFileCount} protocol file(s) checked, no problems");
            return CliApplication.Ok;
        }

        throw new ProtocolValidationException(ValidationMessage(result));
    }

    internal static string ValidationMessage(ProtocolValidationResult result)
    {
        var lines = new List<string>(result.Problems);
        lines.Add($"{result.Problems.Count} problem(s) in {result.ProtocolFileCount} protocol file(s)");
        return string.Join("\n", lines);
    }

    internal static int Versions(CommandContext context)
    {
        context.Write(context.CatalogQueries.GetVersions(), CliJsonContext.Default.ProtocolVersionsResult);
        return CliApplication.Ok;
    }

    internal static int EntityTypes(CommandContext context, int? protocolVersion, string? filter)
    {
        protocolVersion = OptionValues.ProtocolVersion(protocolVersion);

        if (protocolVersion is null)
        {
            var catalog = context.Catalog;
            var protocol = NewestEntityProtocol(catalog);
            context.Write(
                EntityTypeLoader.Load(catalog, context.DataRoot, protocol, filter),
                CliJsonContext.Default.EntityTypesResult);
            return CliApplication.Ok;
        }

        var selected = protocolVersion.Value;
        var single = ProtocolCatalog.Create(context.DataRoot, selected, selected);
        context.Write(
            EntityTypeLoader.Load(single, context.DataRoot, selected, filter),
            CliJsonContext.Default.EntityTypesResult);
        return CliApplication.Ok;
    }

    internal static int NewestEntityProtocol(ProtocolCatalog catalog)
    {
        var candidates = catalog.Protocols
            .Where(item => item.Value.EntitySources.Count > 0)
            .Select(item => item.Key)
            .ToArray();

        if (candidates.Length == 0)
            throw new ProtocolNotFoundException("No loaded protocol has an entity type registry.");

        return candidates[^1];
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

    internal static int Version(DataRootResolver dataRoots, ParseResult parseResult, TextWriter output)
    {
        output.WriteLine($"mcfacts {CliApplication.InformationalVersion}");

        try
        {
            var resolved = dataRoots.TryGet(parseResult);
            if (resolved is null)
            {
                output.WriteLine("data: not configured (--data or MCFACTS_DATA)");
                return CliApplication.Ok;
            }

            var summary = ProtocolDataLoader.Summarize(new ProtocolDataOptions(), resolved);
            output.WriteLine(
                $"data {summary.MinecraftVersion} (pv {summary.ProtocolVersion}), " +
                $"{summary.ProtocolCount} protocols");
        }
        catch (Exception exception)
        {
            output.WriteLine($"data: unavailable ({Describe(exception)})");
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

    internal static void WriteSchema(SchemaResult result, TextWriter output, TextWriter diagnostics)
    {
        diagnostics.WriteLine($"Id: {result.Id}");
        diagnostics.WriteLine($"Name: {result.Name}");
        diagnostics.WriteLine($"ComplexityScore: {result.ComplexityScore}");
        diagnostics.WriteLine($"Tier: {result.Tier}");
        diagnostics.WriteLine();
        output.WriteLine(result.Schema);
    }
}
