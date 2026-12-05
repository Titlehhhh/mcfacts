using System;
using System.CommandLine;
using MinecraftData;

namespace McFacts.Cli;

internal sealed class DataRootResolver(
    Option<string?> dataOption,
    Func<string?>? environment = null,
    Func<string>? currentDirectory = null)
{
    private string? FromEnvironment() =>
        environment is null
            ? Environment.GetEnvironmentVariable(DataRoot.RootEnvironmentVariable)
            : environment();

    private string BaseDirectory() =>
        currentDirectory is null ? Environment.CurrentDirectory : currentDirectory();

    internal DataRoot? TryGet(ParseResult parseResult)
    {
        var fromCli = parseResult.GetValue(dataOption);
        var fromEnvironment = FromEnvironment();

        if (string.IsNullOrWhiteSpace(fromCli) && string.IsNullOrWhiteSpace(fromEnvironment))
            return null;

        return DataRoot.Resolve(fromCli, fromEnvironment, BaseDirectory());
    }

    internal DataRoot Get(ParseResult parseResult)
    {
        var resolved = TryGet(parseResult);
        if (resolved is not null)
            return resolved;

        throw new InvalidOptionValueException(
            "No minecraft-data checkout is configured. Pass --data <path to the checkout root " +
            $"(the folder containing data/)> or set {DataRoot.RootEnvironmentVariable}.");
    }
}
