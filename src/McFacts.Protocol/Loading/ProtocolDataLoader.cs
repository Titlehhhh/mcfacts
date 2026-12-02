using System.Threading;
using System.Threading.Tasks;
using McFacts.Protocol.Caching;
using McFacts.Protocol.Repository;
using ProtoCore;

namespace McFacts.Protocol.Loading;

public sealed record ProtocolDataOptions(int FromProtocol = 735, int ToProtocol = 777);

public static class ProtocolDataLoader
{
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
