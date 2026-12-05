using System;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using MinecraftData;
using ProtoCore;

namespace McFacts.Cli;

internal static class CliApplication
{
    internal const int Ok = 0;

    internal const int UnexpectedError = 1;

    internal const int InvalidArguments = 2;

    internal const int NotFound = 3;
    internal const int LoadError = 4;

    internal const int ValidationFailed = 5;

    private const string MissingCommandText = "Required command was not provided.";

    private const string Description = """
        Protocol facts for the Minecraft Java protocol, read from a minecraft-data checkout.

        exit codes: 0 ok, 1 unexpected error, 2 invalid args, 3 not found, 4 data load error, 5 data validation failed
        """;

    private const string FilterDescription =
        "Keep only ids that contain every '|'-separated token of this text. An empty filter keeps everything; a filter made only of '|' separators is invalid.";

    private const string ChunkFilterDescription =
        "Keep only ids that contain every '|'-separated token of this text.";

    internal static string InformationalVersion { get; } =
        WithoutBuildMetadata(
            typeof(CliApplication).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(CliApplication).Assembly.GetName().Version?.ToString()
            ?? "unknown");

    private static string WithoutBuildMetadata(string version)
    {
        var plus = version.IndexOf('+');
        return plus < 0 ? version : version[..plus];
    }

    internal static int Run(string[] args) => Run(args, Console.Out, Console.Error);

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var root = BuildCommandTree(out var dataRoot);
        var parseResult = root.Parse(args);

        if (parseResult.Errors.Count > 0)
            return ReportInvalidArguments(parseResult, output, error);

        try
        {
            return parseResult.Invoke(new InvocationConfiguration
            {
                Output = output,
                Error = error,
                EnableDefaultExceptionHandler = false
            });
        }
        catch (Exception exception)
        {
            return Report(exception, ExitCodeFor(exception), error);
        }
    }

    internal static RootCommand BuildCommandTree(out DataRootResolver dataRoot)
    {
        var data = NewOption<string?>("--data",
            "Root of the minecraft-data checkout (the folder that contains data/). Falls back to MCFACTS_DATA.");
        var format = NewOption<string?>("--format", "Output format: json (default) or toon.");

        dataRoot = new DataRootResolver(data);

        var resolver = dataRoot;
        var contexts = new ContextFactory(resolver, format);

        var root = new RootCommand(Description) { data, format };

        var stockVersion = root.Options.OfType<VersionOption>().FirstOrDefault();
        if (stockVersion is not null)
            root.Options.Remove(stockVersion);

        var version = NewOption<bool>("--version",
            "Print the tool version and a one-line description of the data checkout.");
        version.Action = new VersionAction(dataRoot);
        root.Add(version);

        CommandContext Context(ParseResult parseResult) => contexts.Create(parseResult);

        Command NewCommand(string name, string description, params Option[] options) =>
            NewCommandCore(name, description, includeFormat: true, options);

        Command NewCommandCore(string name, string description, bool includeFormat, params Option[] options)
        {
            var command = new Command(name, description);
            foreach (var option in options)
                command.Add(option);

            if (includeFormat)
                command.Add(format);

            command.Add(data);
            return command;
        }

        var packetsFilter = NewOption<string?>("--filter", FilterDescription);
        var packets = NewCommand("packets", "Packet ids grouped by protocol namespace.", packetsFilter);
        packets.SetAction(parseResult =>
            CliCommands.Packets(Context(parseResult), parseResult.GetValue(packetsFilter)));
        root.Add(packets);

        var typesFilter = NewOption<string?>("--filter", FilterDescription);
        var types = NewCommand("types", "Type ids known to the protocol.", typesFilter);
        types.SetAction(parseResult =>
            CliCommands.Types(Context(parseResult), parseResult.GetValue(typesFilter)));
        root.Add(types);

        var nativeTypes = NewCommand("native-types", "Native (primitive) type names.");
        nativeTypes.SetAction(parseResult => CliCommands.NativeTypes(Context(parseResult)));
        root.Add(nativeTypes);

        var typesByKind = NewCommand("types-by-kind", "Type ids grouped by kind.");
        typesByKind.SetAction(parseResult => CliCommands.TypesByKind(Context(parseResult)));
        root.Add(typesByKind);

        var usageTop = NewOption<int?>("--top", "Keep only the N most used targets.");
        var usageKind = NewOption<string?>("--kind",
            "Only targets of this kind: packet, type, shape or native.");
        var usage = NewCommand("usage", "Targets ordered by how often the protocol uses them.", usageTop, usageKind);
        usage.SetAction(parseResult => CliCommands.Usage(
            Context(parseResult),
            parseResult.GetValue(usageTop),
            OptionValues.UsageKind(parseResult.GetValue(usageKind))));
        root.Add(usage);

        var usersId = new Argument<string>("id") { Description = "Packet, type, native or shape id." };
        var users = NewCommand("users", "Packets and types that use a target id.");
        users.Add(usersId);
        users.SetAction(parseResult =>
            CliCommands.Users(Context(parseResult), parseResult.GetRequiredValue(usersId)));
        root.Add(users);

        var depsId = new Argument<string>("id") { Description = "Packet or type id." };
        var deps = NewCommand("deps", "Targets a packet or type depends on.");
        deps.Add(depsId);
        deps.SetAction(parseResult =>
            CliCommands.Dependencies(Context(parseResult), parseResult.GetRequiredValue(depsId)));
        root.Add(deps);

        var packetId = new Argument<string>("packet-id") { Description = "Packet id, for example play.toClient.teams." };
        var packet = NewCommand("packet", "Schema of one packet in every protocol range it exists in.");
        packet.Add(packetId);
        packet.SetAction(parseResult =>
            CliCommands.Packet(Context(parseResult), parseResult.GetRequiredValue(packetId)));
        root.Add(packet);

        var typeId = new Argument<string>("type-id") { Description = "Type id, for example string." };
        var type = NewCommand("type", "Schema of one type in every protocol range it exists in.");
        type.Add(typeId);
        type.SetAction(parseResult =>
            CliCommands.Type(Context(parseResult), parseResult.GetRequiredValue(typeId)));
        root.Add(type);

        var compositionId = new Argument<string>("packet-id") { Description = "Packet id, for example play.toClient.teams." };
        var composition = NewCommand("composition",
            "ProtoDef kinds and named type ids a packet is composed of.");
        composition.Add(compositionId);
        composition.SetAction(parseResult =>
            CliCommands.Composition(Context(parseResult), parseResult.GetRequiredValue(compositionId)));
        root.Add(composition);

        var idsPacketId = new Argument<string?>("packet-id")
        {
            Description = "Packet id; omit it when --pv is used.",
            Arity = ArgumentArity.ZeroOrOne
        };
        var idsPv = NewOption<int?>("--pv", "Protocol version; selects the numeric id map mode.");
        var idsNs = NewOption<string?>("--ns", "Only namespaces equal to or under this namespace, for example play.");
        var idsDirection = NewOption<string?>("--direction", "Only namespaces ending with this direction, for example toClient.");
        var ids = NewCommand("ids", "Numeric wire ids of one packet, or of every packet at one protocol version.",
            idsPv, idsNs, idsDirection);
        ids.Add(idsPacketId);
        ids.SetAction(parseResult => CliCommands.Ids(
            Context(parseResult),
            parseResult.GetValue(idsPacketId),
            parseResult.GetValue(idsPv),
            parseResult.GetValue(idsNs),
            parseResult.GetValue(idsDirection)));
        root.Add(ids);

        var chunksKind = NewOption<string?>("--kind", "Chunk kind: all (default), packet or type.");
        var chunksFilter = NewOption<string?>("--filter", ChunkFilterDescription);
        var chunksMaxChars = NewOption<int?>("--max-chars", "Maximum characters of the chunk text (default: 900).");
        var chunks = NewCommand("chunks", "RAG text chunks built from packets and types.",
            chunksKind, chunksFilter, chunksMaxChars);
        chunks.SetAction(parseResult => CliCommands.Chunks(
            Context(parseResult),
            OptionValues.ChunkKind(parseResult.GetValue(chunksKind)),
            parseResult.GetValue(chunksFilter),
            parseResult.GetValue(chunksMaxChars)));
        root.Add(chunks);

        var stats = NewCommand("stats", "Packet counts by complexity tier and namespace.");
        stats.SetAction(parseResult => CliCommands.Stats(Context(parseResult)));
        root.Add(stats);

        var versions = NewCommand("versions", "Protocol numbers mapped to Minecraft release names.");
        versions.SetAction(parseResult => CliCommands.Versions(Context(parseResult)));
        root.Add(versions);

        var validate = NewCommandCore("validate",
            "Check the data for missing or dangling packet schemas (problems on stderr, exit 5).",
            includeFormat: false);
        validate.SetAction(parseResult => CliCommands.Validate(Context(parseResult)));
        root.Add(validate);

        var entityTypesPv = NewOption<int?>("--pv",
            "Protocol version (default: the newest loaded protocol that has an entity registry).");
        var entityTypesFilter = NewOption<string?>("--filter", "Keep only entity names that contain this text.");
        var entityTypes = NewCommand("entity-types", "Entity type ids mapped to names for one protocol version.",
            entityTypesPv, entityTypesFilter);
        entityTypes.SetAction(parseResult => CliCommands.EntityTypes(
            Context(parseResult),
            parseResult.GetValue(entityTypesPv),
            parseResult.GetValue(entityTypesFilter)));
        root.Add(entityTypes);

        var order = NewCommand("order", "Type build order, simple to complex.");
        order.SetAction(parseResult => CliCommands.Order(Context(parseResult)));
        root.Add(order);

        var graphNs = NewOption<string?>("--ns", "Only namespaces equal to or under this namespace, for example play.");
        var graphDirection = NewOption<string?>("--direction", "Only namespaces ending with this direction, for example toClient.");
        var graphExcludeTypes = NewOption<bool>("--exclude-types",
            "Leave type definition nodes out of the graph (default: include them).");
        var graph = NewCommand("graph", "Packet and type dependency graph.",
            graphNs, graphDirection, graphExcludeTypes);
        graph.SetAction(parseResult => CliCommands.Graph(
            Context(parseResult),
            parseResult.GetValue(graphNs),
            parseResult.GetValue(graphDirection),
            parseResult.GetValue(graphExcludeTypes)));
        root.Add(graph);

        return root;
    }

    internal static int ExitCodeFor(Exception exception) => exception switch
    {
        ProtocolValidationException => ValidationFailed,
        ProtocolNotFoundException => NotFound,
        ProtocolDataException => LoadError,
        InvalidOptionValueException => InvalidArguments,
        _ => UnexpectedError
    };

    private static int Report(Exception exception, int exitCode, TextWriter error)
    {
        if (exception is ProtocolLoadException loadException)
        {
            error.WriteLine(loadException.Message);
            foreach (var detail in loadException.Details)
                error.WriteLine(detail);

            return exitCode;
        }

        var message = exitCode == UnexpectedError
            ? $"{exception.GetType().Name}: {exception.Message}"
            : exception.Message;

        error.WriteLine(message);
        return exitCode;
    }

    private static int ReportInvalidArguments(ParseResult parseResult, TextWriter output, TextWriter error)
    {
        if (IsMissingCommand(parseResult))
        {
            WriteMissingCommand(parseResult, output);
            return InvalidArguments;
        }

        var numericError = FindNumericParseError(parseResult);
        if (numericError is not null)
        {
            error.WriteLine(numericError);
            return InvalidArguments;
        }

        parseResult.Invoke(new InvocationConfiguration
        {
            Output = output,
            Error = error,
            EnableDefaultExceptionHandler = false
        });

        return InvalidArguments;
    }

    private static bool IsMissingCommand(ParseResult parseResult) =>
        parseResult.Errors.Count == 1
        && parseResult.Errors[0].Message == MissingCommandText;

    private static void WriteMissingCommand(ParseResult parseResult, TextWriter output)
    {
        output.WriteLine(MissingCommandText);
        output.WriteLine();
        parseResult.Invoke(new InvocationConfiguration
        {
            Output = output,
            Error = TextWriter.Null,
            EnableDefaultExceptionHandler = false
        });
    }

    private static string? FindNumericParseError(ParseResult parseResult)
    {
        foreach (var error in parseResult.Errors)
        {
            if (error.SymbolResult is not OptionResult optionResult)
                continue;

            if (!IsIntegerOption(optionResult.Option))
                continue;

            var token = optionResult.Tokens.LastOrDefault();
            if (token is null)
                continue;

            if (int.TryParse(token.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                continue;

            return $"Invalid option '{optionResult.Option.Name}': expected an integer, got '{token.Value}'.";
        }

        return null;
    }

    private static bool IsIntegerOption(Option option) =>
        option.ValueType == typeof(int) || option.ValueType == typeof(int?);

    private static Option<T> NewOption<T>(string name, string description) =>
        new(name) { Description = description };

    private sealed class ContextFactory(DataRootResolver dataRoots, Option<string?> formatOption)
    {
        internal CommandContext Create(ParseResult parseResult) =>
            CommandContext.Create(parseResult, dataRoots, formatOption);
    }

    private sealed class VersionAction(DataRootResolver dataRoots) : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult) =>
            CliCommands.Version(
                dataRoots,
                parseResult,
                parseResult.InvocationConfiguration.Output ?? Console.Out);
    }
}
