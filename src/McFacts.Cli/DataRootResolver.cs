using System;
using System.CommandLine;
using MinecraftData;

namespace McFacts.Cli;

/// <summary>
/// Resolves the data checkout once per process from the global <c>--data</c> option and
/// <see cref="DataRoot.RootEnvironmentVariable"/>, then hands the same value to every handler.
/// </summary>
internal sealed class DataRootResolver(Option<string?> dataOption)
{
    private DataRoot? _resolved;

    internal DataRoot Get(ParseResult parseResult)
    {
        if (_resolved is not null)
            return _resolved;

        var fromCli = parseResult.GetValue(dataOption);
        var fromEnvironment = Environment.GetEnvironmentVariable(DataRoot.RootEnvironmentVariable);

        // The library reports the bare fact; naming the CLI's own options is the CLI's job.
        if (string.IsNullOrWhiteSpace(fromCli) && string.IsNullOrWhiteSpace(fromEnvironment))
        {
            throw new ProtocolDataException(
                "No minecraft-data checkout is configured. Pass --data <path to the checkout root " +
                $"(the folder containing data/)> or set {DataRoot.RootEnvironmentVariable}.");
        }

        return _resolved = DataRoot.Resolve(fromCli, fromEnvironment);
    }
}
