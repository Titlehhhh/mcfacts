using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;

namespace McFacts.Protocol.Loading;

public static class ProtocolDataLoader
{
    public static ProtocolDataSummary Summarize(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var catalog = ProtocolLoader.LoadCatalog(
            dataRoot, options.FromProtocol, options.ToProtocol, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (catalog.Protocols.Count == 0)
            throw new ProtocolDataException(
                $"No protocols between {options.FromProtocol} and {options.ToProtocol} in the catalogue.");

        var newest = catalog.Protocols.Last();

        return new ProtocolDataSummary(
            NewestMinecraftVersion(newest.Value.MinecraftVersions),
            newest.Key,
            catalog.Protocols.Count);
    }

    private static string NewestMinecraftVersion(IReadOnlyCollection<string> versions)
    {
        var newest = versions.First();
        foreach (var candidate in versions)
        {
            if (CompareReleases(candidate, newest) > 0)
                newest = candidate;
        }

        return newest;
    }

    private static int CompareReleases(string left, string right)
    {
        var leftParts = left.Split('.');
        var rightParts = right.Split('.');

        for (var index = 0; index < Math.Min(leftParts.Length, rightParts.Length); index++)
        {
            var leftIsNumber = int.TryParse(leftParts[index], out var leftNumber);
            var rightIsNumber = int.TryParse(rightParts[index], out var rightNumber);

            if (leftIsNumber && rightIsNumber)
            {
                if (leftNumber != rightNumber)
                    return leftNumber.CompareTo(rightNumber);
            }
            else
            {
                var comparison = string.CompareOrdinal(leftParts[index], rightParts[index]);
                if (comparison != 0)
                    return comparison;
            }
        }

        return leftParts.Length.CompareTo(rightParts.Length);
    }

    public static IProtocolRepository LoadRepository(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var catalog = ProtocolLoader.LoadCatalog(
            dataRoot, options.FromProtocol, options.ToProtocol, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var range = new ProtocolRange(options.FromProtocol, options.ToProtocol);

        ProtocolLoader.ParseInto(
            catalog, dataRoot, options.MaxDegreeOfParallelism, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var histories = HistoryBuilder.Build(catalog);
        return new ProtocolRepository(range, catalog, histories);
    }

    public static ProtocolValidationResult Validate(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ProtocolLoader.ValidateProtocols(
            dataRoot,
            options.FromProtocol,
            options.ToProtocol,
            options.MaxDegreeOfParallelism,
            cancellationToken);
    }
}
