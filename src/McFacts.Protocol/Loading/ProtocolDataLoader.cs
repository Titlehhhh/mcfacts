using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using McFacts.Protocol.Caching;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;

namespace McFacts.Protocol.Loading;

public sealed record ProtocolDataOptions(int FromProtocol = 735, int ToProtocol = 777);

/// <summary>
/// A cheap description of a data checkout: the newest Minecraft version and protocol number in
/// the catalogue, how many protocols the range covers, and the leading bytes of the model
/// fingerprint. Built from the catalogue only, so no <c>protocol.json</c> is parsed.
/// </summary>
public sealed record ProtocolDataSummary(
    string MinecraftVersion,
    int ProtocolVersion,
    int ProtocolCount,
    string Fingerprint);

public static class ProtocolDataLoader
{
    /// <summary>
    /// Describes the data checkout behind the catalogue for the <c>--version</c> data line.
    /// Only <c>dataPaths.json</c> and the per-version <c>version.json</c> files are read for the
    /// catalogue; the fingerprint additionally hashes the contents of the in-range
    /// <c>protocol.json</c> files.
    /// </summary>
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
        var fingerprint = Convert.ToHexString(
            ProtocolModelCache.Fingerprint(catalog, options, dataRoot))[..8].ToLowerInvariant();

        return new ProtocolDataSummary(
            NewestMinecraftVersion(newest.Value.MinecraftVersions),
            newest.Key,
            catalog.Protocols.Count,
            fingerprint);
    }

    /// <summary>
    /// The newest release name of one protocol. Releases sort numerically by their dot-separated
    /// components; anything that is not numeric falls back to ordinal comparison.
    /// </summary>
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

    /// <summary>
    /// Loads the version catalogue only (<c>dataPaths.json</c> + <c>version.json</c>); no
    /// <c>protocol.json</c> is parsed and no repository is built.
    /// </summary>
    public static ProtocolCatalog LoadCatalog(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ProtocolLoader.LoadCatalog(
            dataRoot, options.FromProtocol, options.ToProtocol, cancellationToken);
    }

    /// <summary>
    /// Loads the protocol access layer for the requested range.
    /// </summary>
    /// <remarks>
    /// When a cache built by <see cref="BuildModelCache"/> matches the checkout, the model
    /// is restored from it and no <c>protocol.json</c> is parsed. A missing or stale cache is
    /// not an error: the model is then built from the data exactly as before.
    /// </remarks>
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

        if (ProtocolModelCache.TryLoad(catalog, options, dataRoot, out var cached))
            return new ProtocolRepository(range, catalog, cached.Histories, cached.NativeTypes);

        ProtocolLoader.ParseInto(catalog, dataRoot, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var histories = HistoryBuilder.Build(catalog);
        return new ProtocolRepository(range, catalog, histories);
    }

    /// <summary>
    /// Parses the data range, builds the model and writes it next to the checkout. This is the
    /// <c>data build-cache</c> path; it never reads the cache it is about to replace.
    /// </summary>
    public static ModelCacheBuildResult BuildModelCache(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var catalog = ProtocolLoader.LoadCatalog(
            dataRoot, options.FromProtocol, options.ToProtocol, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        ProtocolLoader.ParseInto(catalog, dataRoot, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var histories = HistoryBuilder.Build(catalog);
        return ProtocolModelCache.Save(
            catalog,
            options,
            dataRoot,
            histories,
            HistoryBuilder.GetNativeTypeNames(catalog));
    }

    /// <summary>
    /// Loads and checks the data checkout without building a repository. This is the
    /// <c>validate</c> path and the only place the data-integrity validator runs.
    /// </summary>
    public static ProtocolValidationResult Validate(
        ProtocolDataOptions options,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ProtocolLoader.ValidateProtocols(
            dataRoot, options.FromProtocol, options.ToProtocol, cancellationToken);
    }
}
