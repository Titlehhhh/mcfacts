using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using McFacts.Protocol.Caching;
using McFacts.Protocol.Repository;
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
    /// Only <c>dataPaths.json</c> and the per-version <c>version.json</c> files are read; the
    /// fingerprint additionally stats the in-range <c>protocol.json</c> files but never opens
    /// them.
    /// </summary>
    public static async Task<ProtocolDataSummary> SummarizeAsync(
        ProtocolDataOptions options,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ProtocolLoader.LoadCatalogAsync(options.FromProtocol, options.ToProtocol);
        cancellationToken.ThrowIfCancellationRequested();

        if (catalog.Protocols.Count == 0)
            throw new InvalidOperationException(
                $"No protocols between {options.FromProtocol} and {options.ToProtocol} in the catalogue.");

        var newest = catalog.Protocols.Last();
        var fingerprint = Convert.ToHexString(
            ProtocolModelCache.Fingerprint(new ProtocolMap(catalog), options))[..8].ToLowerInvariant();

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
    public static async Task<ProtocolCatalog> LoadCatalogAsync(
        ProtocolDataOptions options,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ProtocolLoader.LoadCatalogAsync(options.FromProtocol, options.ToProtocol);
        cancellationToken.ThrowIfCancellationRequested();
        return catalog;
    }

    /// <summary>
    /// Loads the protocol access layer for the requested range.
    /// </summary>
    /// <remarks>
    /// When a cache built by <see cref="BuildModelCacheAsync"/> matches the checkout, the model
    /// is restored from it and no <c>protocol.json</c> is parsed. A missing or stale cache is
    /// not an error: the model is then built from the data exactly as before.
    /// </remarks>
    public static async Task<IProtocolRepository> LoadRepositoryAsync(
        ProtocolDataOptions options,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ProtocolLoader.LoadCatalogAsync(options.FromProtocol, options.ToProtocol);
        cancellationToken.ThrowIfCancellationRequested();

        var map = new ProtocolMap(catalog);
        var range = new ProtocolRange(options.FromProtocol, options.ToProtocol);

        if (ProtocolModelCache.TryLoad(map, options, out var cached))
            return new ProtocolRepository(range, map, cached.Histories, cached.NativeTypes);

        await ProtocolLoader.ParseIntoAsync(map);
        cancellationToken.ThrowIfCancellationRequested();

        var histories = HistoryBuilder.Build(map);
        return new ProtocolRepository(range, map, histories);
    }

    /// <summary>
    /// Parses the data range, builds the model and writes it next to the checkout. This is the
    /// <c>data build-cache</c> path; it never reads the cache it is about to replace.
    /// </summary>
    public static async Task<ModelCacheBuildResult> BuildModelCacheAsync(
        ProtocolDataOptions options,
        CancellationToken cancellationToken = default)
    {
        var catalog = await ProtocolLoader.LoadCatalogAsync(options.FromProtocol, options.ToProtocol);
        cancellationToken.ThrowIfCancellationRequested();

        var map = new ProtocolMap(catalog);
        await ProtocolLoader.ParseIntoAsync(map);
        cancellationToken.ThrowIfCancellationRequested();

        var histories = HistoryBuilder.Build(map);
        return ProtocolModelCache.Save(
            map,
            options,
            histories,
            HistoryBuilder.GetNativeTypeNames(map));
    }

    /// <summary>
    /// Loads and checks the data checkout without building a repository. This is the
    /// <c>validate</c> path and the only place the data-integrity validator runs.
    /// </summary>
    public static async Task<ProtocolValidationResult> ValidateAsync(
        ProtocolDataOptions options,
        CancellationToken cancellationToken = default)
    {
        var result = await ProtocolLoader.ValidateProtocolsAsync(options.FromProtocol, options.ToProtocol);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
