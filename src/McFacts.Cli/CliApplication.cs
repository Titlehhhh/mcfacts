using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Invocation;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace McFacts.Cli;

/// <summary>
/// Builds the command tree and turns everything that goes wrong into one of the
/// documented exit codes.
/// </summary>
internal static class CliApplication
{
    internal const int Ok = 0;

    /// <summary>
    /// Unexpected failure, and also the code for a data-integrity violation reported by
    /// <c>validate</c>: the request was fine, the data is not.
    /// </summary>
    internal const int UnexpectedError = 1;
    internal const int ValidationFailed = 1;
    internal const int InvalidArguments = 2;
    internal const int NotFound = 3;
    internal const int LoadError = 4;
    internal const int InvalidFormat = 5;

    private const string Description = """
        Protocol facts for the Minecraft Java protocol, read from a minecraft-data checkout.

        exit codes: 0 ok, 1 unexpected error, 2 invalid args, 3 not found, 4 load error, 5 invalid format
        """;

    private const string FilterDescription =
        "Keep only ids that contain every '|'-separated token of this text.";

    /// <summary>
    /// The package version, taken from the assembly metadata like the framework's own
    /// <c>--version</c> did, so the two cannot drift apart.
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

    internal static async Task<int> RunAsync(string[] args)
    {
        var parseResult = BuildCommandTree().Parse(args);

        // System.CommandLine reports bad input through ParseResult.Errors and
        // would exit with 1. The CLI contract reserves 1 for unexpected
        // failures, so bad input is reported here as 2 instead.
        if (parseResult.Errors.Count > 0)
            return await ReportInvalidArgumentsAsync(parseResult);

        try
        {
            return await parseResult.InvokeAsync(new InvocationConfiguration
            {
                // stdout carries the payload only; help, usage and diagnostics
                // belong to stderr.
                Output = Console.Error,
                Error = Console.Error,
                EnableDefaultExceptionHandler = false
            });
        }
        catch (ArgumentException exception)
        {
            return Report(exception.Message, NotFound);
        }
        catch (KeyNotFoundException exception)
        {
            return Report(exception.Message, NotFound);
        }
        catch (InvalidOperationException exception)
        {
            return Report(exception.Message, LoadError);
        }
        catch (Exception exception)
        {
            return Report($"{exception.GetType().Name}: {exception.Message}", UnexpectedError);
        }
    }

    private static int Report(string message, int exitCode)
    {
        Console.Error.WriteLine(message);
        return exitCode;
    }

    private static async Task<int> ReportInvalidArgumentsAsync(ParseResult parseResult)
    {
        // The framework's own parse-error action prints the messages and the
        // usage text; it just exits with 1, which this CLI reserves for
        // unexpected failures, so the code is replaced with 2 here.
        await parseResult.InvokeAsync(new InvocationConfiguration
        {
            Output = Console.Error,
            Error = Console.Error,
            EnableDefaultExceptionHandler = false
        });

        return InvalidArguments;
    }

    private static RootCommand BuildCommandTree()
    {
        var data = NewOption<string?>("--data",
            "Root of the minecraft-data checkout (the folder that contains data/). Falls back to MCFACTS_DATA.");
        var format = NewOption<string?>("--format", "Output format: json (default) or toon.");

        var commands = new CliCommands(data, format);
        var root = new RootCommand(Description) { data, format };

        // `--version` keeps its standard option (name, help text, abbreviation) but reports the
        // data checkout after the version line, and unlike the framework's default action it
        // accepts the global --data option so the version can describe that checkout.
        var versionOption = root.Options.OfType<VersionOption>().FirstOrDefault();
        if (versionOption is not null)
        {
            // The stock validator rejects "--version --data ..."; this version wants the global
            // --data option so it can describe that checkout.
            versionOption.Validators.Clear();
            versionOption.Action = new VersionAction(commands.Version);
        }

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
        packets.SetAction(parseResult => commands.Packets(parseResult, packetsFilter));
        root.Add(packets);

        var typesFilter = NewOption<string?>("--filter", FilterDescription);
        var types = NewCommand("types", "Type ids known to the protocol.", typesFilter);
        types.SetAction(parseResult => commands.Types(parseResult, typesFilter));
        root.Add(types);

        var nativeTypes = NewCommand("native-types", "Native (primitive) type names.");
        nativeTypes.SetAction(parseResult => commands.NativeTypes(parseResult));
        root.Add(nativeTypes);

        var typesByKind = NewCommand("types-by-kind", "Type ids grouped by kind.");
        typesByKind.SetAction(parseResult => commands.TypesByKind(parseResult));
        root.Add(typesByKind);

        var usageTop = NewOption<int?>("--top", "Keep only the N most used targets.");
        var usageKind = NewOption<string?>("--kind",
            "Only targets of this kind: packet, type, shape or native.");
        var usage = NewCommand("usage", "Targets ordered by how often the protocol uses them.", usageTop, usageKind);
        usage.SetAction(parseResult => commands.Usage(parseResult, usageTop, usageKind));
        root.Add(usage);

        var usersId = new Argument<string>("id") { Description = "Packet, type, native or shape id." };
        var users = NewCommand("users", "Packets and types that use a target id.");
        users.Add(usersId);
        users.SetAction(parseResult => commands.Users(parseResult, usersId));
        root.Add(users);

        var depsId = new Argument<string>("id") { Description = "Packet or type id." };
        var deps = NewCommand("deps", "Targets a packet or type depends on.");
        deps.Add(depsId);
        deps.SetAction(parseResult => commands.Dependencies(parseResult, depsId));
        root.Add(deps);

        var packetId = new Argument<string>("packet-id") { Description = "Packet id, for example play.toClient.teams." };
        var packet = NewCommand("packet", "Schema of one packet in every protocol range it exists in.");
        packet.Add(packetId);
        packet.SetAction(parseResult => commands.Packet(parseResult, packetId));
        root.Add(packet);

        var typeId = new Argument<string>("type-id") { Description = "Type id, for example string." };
        var type = NewCommand("type", "Schema of one type in every protocol range it exists in.");
        type.Add(typeId);
        type.SetAction(parseResult => commands.Type(parseResult, typeId));
        root.Add(type);

        var compositionId = new Argument<string>("packet-id") { Description = "Packet id, for example play.toClient.teams." };
        var composition = NewCommand("composition", "Type ids a packet is composed of.");
        composition.Add(compositionId);
        composition.SetAction(parseResult => commands.Composition(parseResult, compositionId));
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
        ids.SetAction(parseResult => commands.Ids(parseResult, idsPacketId, idsPv, idsNs, idsDirection));
        root.Add(ids);

        var chunksKind = NewOption<string?>("--kind", "Chunk kind: all (default), packet or type.");
        var chunksFilter = NewOption<string?>("--filter", FilterDescription);
        var chunksMaxChars = NewOption<int?>("--max-chars", "Maximum characters of the chunk text (default: 900).");
        var chunks = NewCommand("chunks", "RAG text chunks built from packets and types.",
            chunksKind, chunksFilter, chunksMaxChars);
        chunks.SetAction(parseResult => commands.Chunks(parseResult, chunksKind, chunksFilter, chunksMaxChars));
        root.Add(chunks);

        var stats = NewCommand("stats", "Packet counts by complexity tier and namespace.");
        stats.SetAction(parseResult => commands.Stats(parseResult));
        root.Add(stats);

        var versions = NewCommand("versions", "Protocol numbers mapped to Minecraft release names.");
        versions.SetAction(parseResult => commands.Versions(parseResult));
        root.Add(versions);

        var validate = NewCommand("validate",
            "Check the data for missing or dangling packet schemas (problems on stderr, exit 1).");
        validate.SetAction(parseResult => commands.Validate(parseResult));
        root.Add(validate);

        var entityTypesPv = NewOption<int?>("--pv", "Protocol version (default: the newest supported protocol version).");
        var entityTypesFilter = NewOption<string?>("--filter", "Keep only entity names that contain this text.");
        var entityTypes = NewCommand("entity-types", "Entity type ids mapped to names for one protocol version.",
            entityTypesPv, entityTypesFilter);
        entityTypes.SetAction(parseResult => commands.EntityTypes(parseResult, entityTypesPv, entityTypesFilter));
        root.Add(entityTypes);

        var order = NewCommand("order", "Type build order, simple to complex.");
        order.SetAction(parseResult => commands.Order(parseResult));
        root.Add(order);

        var graphNs = NewOption<string?>("--ns", "Only namespaces equal to or under this namespace, for example play.");
        var graphDirection = NewOption<string?>("--direction", "Only namespaces ending with this direction, for example toClient.");
        var graphIncludeTypes = new Option<bool>("--include-types")
        {
            Description = "Include type definition nodes (default: true).",
            DefaultValueFactory = _ => true
        };
        var graph = NewCommand("graph", "Packet and type dependency graph.",
            graphNs, graphDirection, graphIncludeTypes);
        graph.SetAction(parseResult => commands.Graph(parseResult, graphNs, graphDirection, graphIncludeTypes));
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
        buildCache.SetAction(parseResult => commands.BuildCache(parseResult));
        dataCommand.Add(buildCache);
        root.Add(dataCommand);

        return root;
    }

    private static Option<T> NewOption<T>(string name, string description) =>
        new(name) { Description = description };

    /// <summary>
    /// The <c>--version</c> handler. The framework's action type is internal, so the option's
    /// action is supplied through this thin adapter; it runs the normal command-shaped handler
    /// and returns its exit code.
    /// </summary>
    private sealed class VersionAction(Func<ParseResult, Task<int>> handler) : AsynchronousCommandLineAction
    {
        public override Task<int> InvokeAsync(ParseResult parseResult, CancellationToken cancellationToken) =>
            handler(parseResult);
    }
}


