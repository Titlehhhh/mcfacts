using System.Buffers.Binary;
using System.IO;
using McFacts.Protocol.Caching;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;

namespace McFacts.Tests;

/// <summary>
/// The cache is only allowed to be used when it describes exactly the model the current data and
/// the current model-building rules would produce. These tests pin the three ways that silently
/// failed before: a schema change, a content edit that preserves size and mtime, and a damaged
/// body.
/// </summary>
public class ProtocolModelCacheTests : IDisposable
{
    private const string ProtocolJson =
        """{"play":{"toClient":{"types":{"MovementFlags":"u8"}}}}""";

    private readonly CheckoutFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void SaveThenLoadRestoresTheSameModel()
    {
        var (root, options, path, histories) = BuildCache();

        ProtocolModelCache.ResetCorruptionReportForTests();
        var stderr = CaptureError();
        var loaded = TryLoad(root, options, out var cached);
        var report = stderr();

        Assert.True(loaded, report);
        Assert.True(File.Exists(path));
        Assert.Equal(histories.Count, cached.Histories.Count);
        Assert.Equal(histories.Keys.Order(StringComparer.Ordinal), cached.Histories.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void DifferentModelSchemaVersionProducesADifferentFingerprint()
    {
        var (root, options, _, _) = BuildCache();
        var map = NewMap(root, options);

        var current = ProtocolModelCache.ComputeFingerprintBytes(
            map, options, root, ModelBinaryFormat.ModelSchemaVersion);
        var other = ProtocolModelCache.ComputeFingerprintBytes(
            map, options, root, ModelBinaryFormat.ModelSchemaVersion + 1);

        Assert.NotEqual(current, other);
    }

    [Fact]
    public void CacheWrittenForAnotherSchemaVersionIsIgnoredAndDeleted()
    {
        var (root, options, path, _) = BuildCache();
        CorruptSchemaVersion(path);

        ProtocolModelCache.ResetCorruptionReportForTests();
        var stderr = CaptureError();
        var loaded = TryLoad(root, options, out _);
        var report = stderr();

        Assert.False(loaded);
        Assert.False(File.Exists(path));
        Assert.Contains("model cache ignored", report);
    }

    [Fact]
    public void ContentEditWithSameSizeAndTimestampInvalidatesTheFingerprint()
    {
        var (root, options, path, _) = BuildCache();
        var protocolPath = ProtocolPath(root);

        var fingerprintBefore = ProtocolModelCache.ComputeFingerprintBytes(
            NewMap(root, options), options, root);
        var timestamp = File.GetLastWriteTimeUtc(protocolPath);
        var length = new FileInfo(protocolPath).Length;

        // Same length, same mtime, different model: the old fingerprint looked at metadata only.
        var edited = ProtocolJson.Replace("MovementFlags", "MovementFlagz", StringComparison.Ordinal);
        File.WriteAllText(protocolPath, edited);
        File.SetLastWriteTimeUtc(protocolPath, timestamp);

        Assert.Equal(length, new FileInfo(protocolPath).Length);
        Assert.Equal(timestamp, File.GetLastWriteTimeUtc(protocolPath));

        var fingerprintAfter = ProtocolModelCache.ComputeFingerprintBytes(
            NewMap(root, options), options, root);
        Assert.NotEqual(fingerprintBefore, fingerprintAfter);

        Assert.False(TryLoad(root, options, out _));
        Assert.True(File.Exists(path));

        // The normal load sees the edited data, not the cached old model.
        var repository = ProtocolDataLoader.LoadRepository(options, root);
        Assert.Contains("play.toClient.MovementFlagz", repository.GetTypes());
        Assert.DoesNotContain("play.toClient.MovementFlags", repository.GetTypes());
    }

    [Fact]
    public void DamagedBodyIsIgnoredDeletedAndRebuiltFromTheData()
    {
        var (root, options, path, _) = BuildCache();

        var reference = ProtocolModelCache.TryLoad(NewMap(root, options), options, root, out var cached)
            ? cached.Histories.Keys.Order(StringComparer.Ordinal).ToArray()
            : throw new InvalidOperationException("the cache should load before it is damaged");

        var bytes = File.ReadAllBytes(path);
        bytes[^1] ^= 0xFF;
        File.WriteAllBytes(path, bytes);

        ProtocolModelCache.ResetCorruptionReportForTests();
        Assert.False(TryLoad(root, options, out _));
        Assert.False(File.Exists(path));

        var repository = ProtocolDataLoader.LoadRepository(options, root);
        Assert.Equal(reference, repository.GetTypes().Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void ReadOnlyCorruptCacheIsDeletedWithoutThrowing()
    {
        var (root, options, path, _) = BuildCache();
        CorruptSchemaVersion(path);
        File.SetAttributes(path, FileAttributes.ReadOnly);

        ProtocolModelCache.ResetCorruptionReportForTests();
        var loaded = TryLoad(root, options, out _);

        Assert.False(loaded);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void CorruptionIsReportedOnlyOncePerProcess()
    {
        var (root, options, path, _) = BuildCache();
        CorruptSchemaVersion(path);

        ProtocolModelCache.ResetCorruptionReportForTests();

        var first = CaptureError();
        Assert.False(TryLoad(root, options, out _));
        var firstReport = first();
        Assert.Contains("model cache ignored", firstReport);

        // Build a fresh file under the same fingerprint and damage it again.
        BuildCache();
        CorruptSchemaVersion(path);

        var second = CaptureError();
        Assert.False(TryLoad(root, options, out _));
        Assert.Empty(second());
    }

    private (DataRoot Root, ProtocolDataOptions Options, string Path, IReadOnlyDictionary<string, TypeHistory> Histories)
        BuildCache()
    {
        _fixture.WithPcVersions(777, "1.21");
        var protocolPath = Path.Combine(_fixture.DataPath, "pc", "1.21");
        Directory.CreateDirectory(protocolPath);
        File.WriteAllText(Path.Combine(protocolPath, "protocol.json"), ProtocolJson);

        var root = DataRoot.Resolve(_fixture.Root, null);
        var options = new ProtocolDataOptions(777, 777);
        var map = NewMap(root, options);
        ProtoCore.ProtocolLoader.ParseInto(map, root);

        var histories = HistoryBuilder.Build(map);
        var result = ProtocolModelCache.Save(
            map,
            options,
            root,
            histories,
            HistoryBuilder.GetNativeTypeNames(map));

        return (root, options, result.Path, histories);
    }

    private static ProtocolCatalog NewMap(DataRoot root, ProtocolDataOptions options)
    {
        var catalog = ProtoCore.ProtocolLoader.LoadCatalog(
            root, options.FromProtocol, options.ToProtocol);
        return catalog;
    }

    private static bool TryLoad(DataRoot root, ProtocolDataOptions options, out CachedProtocolModel model) =>
        ProtocolModelCache.TryLoad(NewMap(root, options), options, root, out model);

    private static string ProtocolPath(DataRoot root) =>
        Path.Combine(root.DataPath.Value, "pc", "1.21", "protocol.json");

    private static void CorruptSchemaVersion(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var schemaOffset = ModelBinaryFormat.Magic.Length + sizeof(int);
        BinaryPrimitives.WriteInt32LittleEndian(
            bytes.AsSpan(schemaOffset), ModelBinaryFormat.ModelSchemaVersion + 1);
        File.WriteAllBytes(path, bytes);
    }

    private static Func<string> CaptureError()
    {
        var original = Console.Error;
        var writer = new StringWriter();
        Console.SetError(writer);
        return () =>
        {
            Console.SetError(original);
            return writer.ToString();
        };
    }
}
