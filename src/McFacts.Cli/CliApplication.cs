using System;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.Linq;
using System.Reflection;
using MinecraftData;

namespace McFacts.Cli;

/// <summary>
/// Builds the command tree and turns every failure into one of the documented exit codes.
/// </summary>
internal static class CliApplication
{
    internal const int Ok = 0;

    /// <summary>Unexpected failure: a bug, not a condition of the request or the data.</summary>
    internal const int UnexpectedError = 1;

    /// <summary>A request the CLI cannot honour: an unknown option value, a missing argument.</summary>
    internal const int InvalidArguments = 2;

    internal const int NotFound = 3;
    internal const int LoadError = 4;

    /// <summary>The data loaded but failed its integrity check. Only <c>validate</c> reports it.</summary>
    internal const int ValidationFailed = 5;

    private const string Description = """
        Protocol facts for the Minecraft Java protocol, read from a minecraft-data checkout.

        exit codes: 0 ok, 1 unexpected error, 2 invalid args, 3 not found, 4 data load error, 5 data validation failed
        """;

    private const string FilterDescription =
        "Keep only ids that contain every '|'-separated token of this text.";

    /// <summary>
    /// The package version, taken from the assembly metadata, so the tool version and the
    /// package version cannot drift apart.
    /// </summary>
    internal static string InformationalVersion { get; } =
        WithoutBuildMetadata(
            typeof(CliApplication).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(CliApplication).Assembly.GetName().Version?.ToString()
            ?? "unknown");

    private static string WithoutBuildMetadata(string version)
    {
        // The SDK appends "+<commit>" to the informational version when it can see the git
        // repository; that build metadata is not part of the released version.
        var plus = version.IndexOf('+');
        return plus < 0 ? version : version[..plus];
    }

    internal static int Run(string[] args)
    {
        var root = BuildCommandTree(out var dataRoot);
        var parseResult = root.Parse(args);

        // System.CommandLine reports bad input through ParseResult.Errors and
        // would exit with 1. The CLI contract reserves 1 for unexpected
        // failures, so bad input is reported here as 2 instead.
        if (parseResult.Errors.Count > 0)
            return ReportInvalidArguments(parseResult);

        try
        {
            return parseResult.Invoke(new InvocationConfiguration
            {
                // stdout carries the payload only; help, usage and diagnostics
                // belong to stderr.
                Output = Console.Error,
                Error = Console.Error,
                EnableDefaultExceptionHandler = false
            });
        }
        catch (Exception exception)
        {
            return Report(exception, ExitCodeFor(exception));
        }
    }

    /// <summary>
    /// The command tree, exposed to tests so option rules can be checked without starting a
    /// process. <paramref name="dataRoot"/> is the resolver the actions share.
    /// </summary>
    internal static RootCommand BuildCommandTree(out DataRootResolver dataRoot)
    {
        var data = NewOption<string?>("--data",
            "Root of the minecraft-data checkout (the folder that contains data/). Falls back to MCFACTS_DATA.");
        var format = NewOption<string?>("--format", "Output format: json (default) or toon.");

        dataRoot = new DataRootResolver(data);

        // The lambdas below capture this local rather than the out parameter.
        var resolver = dataRoot;
        var contexts = new ContextFactory(resolver, format);

        var root = new RootCommand(Description) { data, format };

        // RootCommand adds the framework's --version; it is replaced below by an ordinary flag
        // with an action that also describes the data checkout. One --version only.
        var stockVersion = root.Options.OfType<VersionOption>().FirstOrDefault();
        if (stockVersion is not null)
            root.Options.Remove(stockVersion);

        var version = NewOption<bool>("--version",
            "Print the tool version and a one-line description of the data checkout.");
        version.Action = new VersionAction(data);
        root.Add(version);

        CommandContext Context(ParseResult parseResult) => contexts.Create(parseResult);

        Command NewCommand(string name, string description, params Option[] options)
        {
            var command = new Command(name, description);
            foreach (var option in options)
                command.Add(option);

            // --data and --format are global: every command carries both so they
            // are accepted before and after the command name.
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
        var composition = NewCommand("composition", "Type ids a packet is composed of.");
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
        var chunksFilter = NewOption<string?>("--filter", FilterDescription);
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

        var validate = NewCommand("validate",
            "Check the data for missing or dangling packet schemas (problems on stderr, exit 5).");
        validate.SetAction(parseResult => CliCommands.Validate(Context(parseResult)));
        root.Add(validate);

        var entityTypesPv = NewOption<int?>("--pv", "Protocol version (default: the newest supported protocol version).");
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

        // `data` groups artifacts derived from a checkout; building the model cache is the
        // first one. The cache makes the other commands skip parsing protocol.json.
        var dataCommand = new Command("data", "Derived artifacts of the data checkout.");
        dataCommand.Add(format);
        dataCommand.Add(data);

        var buildCache = new Command("build-cache",
            "Build the precomputed protocol model cache next to the data checkout.");
        buildCache.Add(format);
        buildCache.Add(data);
        buildCache.SetAction(parseResult => CliCommands.BuildCache(Context(parseResult)));
        dataCommand.Add(buildCache);
        root.Add(dataCommand);

        return root;
    }

    /// <summary>
    /// Maps the domain exception a command raised to the documented exit code. An exception that
    /// is not one of the domain types is a bug: exit 1, never a user or data error.
    /// </summary>
    internal static int ExitCodeFor(Exception exception) => exception switch
    {
        ProtocolValidationException => ValidationFailed,
        ProtocolNotFoundException => NotFound,
        ProtocolDataException => LoadError,
        InvalidOptionValueException => InvalidArguments,
        _ => UnexpectedError
    };

    private static int Report(Exception exception, int exitCode)
    {
        // Domain exceptions already carry a user-facing message; anything else is unexpected,
        // and naming its type is what makes a bug report actionable.
        var message = exitCode == UnexpectedError
            ? $"{exception.GetType().Name}: {exception.Message}"
            : exception.Message;

        Console.Error.WriteLine(message);
        return exitCode;
    }

    private static int ReportInvalidArguments(ParseResult parseResult)
    {
        // The framework's own parse-error action prints the messages and the
        // usage text; it just exits with 1, which this CLI reserves for
        // unexpected failures, so the code is replaced with 2 here.
        parseResult.Invoke(new InvocationConfiguration
        {
            Output = Console.Error,
            Error = Console.Error,
            EnableDefaultExceptionHandler = false
        });

        return InvalidArguments;
    }

    private static Option<T> NewOption<T>(string name, string description) =>
        new(name) { Description = description };

    /// <summary>
    /// Creates the one <see cref="CommandContext"/> of the run. A command action runs once, so the
    /// first call is the only call; the format is validated there, before any handler body.
    /// </summary>
    private sealed class ContextFactory(DataRootResolver dataRoots, Option<string?> formatOption)
    {
        internal CommandContext Create(ParseResult parseResult) =>
            CommandContext.Create(parseResult, dataRoots, formatOption);
    }

    /// <summary>
    /// The <c>--version</c> handler. The framework's action type is internal, so the option's
    /// action is supplied through this thin adapter; it runs the normal command-shaped handler
    /// and returns its exit code.
    /// </summary>
    private sealed class VersionAction(Option<string?> dataOption) : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult) =>
            CliCommands.Version(parseResult.GetValue(dataOption));
    }
}
