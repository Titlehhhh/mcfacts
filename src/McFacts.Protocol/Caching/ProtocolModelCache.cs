using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Repository;
using MinecraftData;
using ProtoCore;
using TruePath;

namespace McFacts.Protocol.Caching;

/// <summary>Constants of the on-disk model cache.</summary>
internal static class ModelBinaryFormat
{
    /// <summary>Eight ASCII bytes at the start of every cache file.</summary>
    public static ReadOnlySpan<byte> Magic => "MCFACTMD"u8;

    /// <summary>
    /// Version of the <em>binary layout</em>: the header fields, the node table, the checksum and
    /// the order of the sections. Bump it when a cache written by the previous code can no longer
    /// be read вЂ” the file is then ignored and rebuilt, never migrated.
    /// </summary>
    public const int FormatVersion = 2;

    /// <summary>
    /// Version of the <em>model construction logic</em>: histories, umbrella types, key
    /// normalization, protocol-range collapse and anything else that turns the parsed
    /// <c>protocol.json</c> trees into the model. Bump it when that logic changes even if the
    /// bytes on disk stay the same, so a cache built by the old rules is not silently reused.
    /// A change to <see cref="FormatVersion"/> alone need not change this number.
    /// </summary>
    public const int ModelSchemaVersion = 2;

    /// <summary>Length of the truncated SHA-256 checkout fingerprint carried in the file name.</summary>
    public const int FingerprintLength = 16;

    /// <summary>Length of the SHA-256 checksum of the payload that follows the header.</summary>
    public const int BodyHashLength = 32;
}

/// <summary>
/// One unique <c>protocol.json</c> and every catalogue entry that points at it, in
/// protocol-number order. Several protocol numbers share one file, so the file (and its parsed
/// tree) appears once.
/// </summary>
internal sealed class ProtocolFileGroup(AbsolutePath path, DataRoot dataRoot)
{
    public AbsolutePath Path { get; } = path;

    public string RelativePath { get; } = path.RelativeTo(dataRoot.DataPath).Value;

    public List<ProtocolInfo> Entries { get; } = new();

    public Protodef.ProtodefProtocol? Protocol => Entries.Count == 0 ? null : Entries[0].Protocol;

    /// <summary>First entry's parsed protocol, failing loudly when the file was never parsed.</summary>
    public Protodef.ProtodefProtocol ParsedProtocol =>
        Protocol ?? throw new InvalidOperationException(
            $"Protocol file '{RelativePath}' has no parsed protocol.");
}

internal static class ProtocolFileGroups
{
    public static List<ProtocolFileGroup> Enumerate(ProtocolCatalog map, DataRoot dataRoot)
    {
        var groups = new List<ProtocolFileGroup>();
        var indexByPath = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var entry in map.Protocols.Values)
        {
            var key = entry.Path.Value;
            if (!indexByPath.TryGetValue(key, out var index))
            {
                index = groups.Count;
                indexByPath.Add(key, index);
                groups.Add(new ProtocolFileGroup(entry.Path, dataRoot));
            }

            groups[index].Entries.Add(entry);
        }

        return groups;
    }
}

/// <summary>
/// A protocol data model restored from the cache: the versioned type histories plus the native
/// type names. The protocol trees the histories point into are attached to the
/// <see cref="ProtocolCatalog"/> by <see cref="ProtocolModelCache.TryLoad"/>.
/// </summary>
internal sealed class CachedProtocolModel(
    IReadOnlyDictionary<string, TypeHistory> histories,
    string[] nativeTypes)
{
    public IReadOnlyDictionary<string, TypeHistory> Histories { get; } = histories;

    public string[] NativeTypes { get; } = nativeTypes;
}

/// <summary>Result of writing a model cache file.</summary>
public sealed record ModelCacheBuildResult(
    string Path,
    long Bytes,
    string Fingerprint,
    int ProtocolFiles,
    int TypeHistories);

/// <summary>
/// Precomputes the protocol data model next to a <c>minecraft-data</c> checkout and reads it
/// back, so a command does not have to parse every <c>protocol.json</c> and rebuild the type
/// histories on each run.
/// </summary>
/// <remarks>
/// <para>
/// The cache is a local artifact of one checkout: it lives in <c>&lt;checkout&gt;/.mcfacts</c>
/// and is never part of the tool package. Building it is explicit
/// (<c>mcfacts data build-cache</c>); using it is automatic and best effort вЂ” a missing,
/// stale, unreadable or corrupt file only costs a normal, uncached load.
/// </para>
/// <para>
/// Invalidation is by fingerprint: the cache file name carries the format version and a hash of
/// everything the model is derived from вЂ” <see cref="ModelBinaryFormat.ModelSchemaVersion"/>,
/// the protocol range, <c>dataPaths.json</c>, the <em>contents</em> of every in-range
/// <c>protocol.json</c> (SHA-256 over the bytes themselves, not their timestamp) and the
/// protocol-number-to-file mapping. Hashing the roughly 6 MB of in-range JSON costs a few
/// milliseconds and is the only way to notice an edit that preserves the file size and
/// modification time. A fingerprint that does not match a file is simply not used.
/// </para>
/// <para>
/// A file that is unreadable as data (wrong format or schema version, failed checksum) is
/// deleted and reported once per process on stderr; an <see cref="IOException"/> such as a file
/// locked by another process is left alone and only costs an uncached load.
/// </para>
/// </remarks>
internal static class ProtocolModelCache
{
    private const string DirectoryName = ".mcfacts";
    private const string FilePrefix = "model-v";
    private const string FileSuffix = ".bin";

    private static int _corruptCacheReported;

    /// <summary>Folder that holds this checkout's cache files.</summary>
    public static string DirectoryPath(DataRoot dataRoot) =>
        Path.Combine(dataRoot.CheckoutRoot.Value, DirectoryName);

    /// <summary>Cache file name for a fingerprint: format version and fingerprint are in the name.</summary>
    public static string FileName(string fingerprint) =>
        $"{FilePrefix}{ModelBinaryFormat.FormatVersion}-{fingerprint}{FileSuffix}";

    /// <summary>
    /// Loads the model from the cache when a cache file matching the current data exists.
    /// On success the parsed protocol trees are attached to <paramref name="map"/> and the
    /// histories are returned; on failure nothing is attached and the caller builds as usual.
    /// </summary>
    internal static bool TryLoad(
        ProtocolCatalog map,
        ProtocolDataOptions options,
        DataRoot dataRoot,
        out CachedProtocolModel model)
    {
        model = null!;

        string? path = null;
        try
        {
            var directory = DirectoryPath(dataRoot);
            if (!Directory.Exists(directory))
                return false;

            var fingerprintBytes = ComputeFingerprintBytes(map, options, dataRoot);
            var fingerprint = Convert.ToHexString(fingerprintBytes).ToLowerInvariant();
            path = Path.Combine(directory, FileName(fingerprint));
            if (!File.Exists(path))
                return false;

            model = ModelGraphReader.Read(File.ReadAllBytes(path), fingerprintBytes, map, dataRoot);
            return true;
        }
        catch (InvalidDataException exception)
        {
            // The file exists under our fingerprint but does not describe our model: it is a
            // corrupt or incompatible cache, not a data error. Remove it so the next run does
            // not pay for reading it again, and say so once per process.
            model = null!;
            if (path is not null)
                DeleteCorruptCache(path);
            ReportIgnoredOnce(exception.Message);
            return false;
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or ArgumentException)
        {
            // The cache cannot be used right now (file busy, permissions, odd path) but it is
            // not known to be wrong: keep it and fall back to the normal load.
            model = null!;
            return false;
        }
    }

    /// <summary>Forgets the "already reported" flag; test seam only.</summary>
    internal static void ResetCorruptionReportForTests() =>
        Volatile.Write(ref _corruptCacheReported, 0);

    private static void ReportIgnoredOnce(string reason)
    {
        if (Interlocked.Exchange(ref _corruptCacheReported, 1) != 0)
            return;

        Console.Error.WriteLine($"model cache ignored: {reason}");
    }

    /// <summary>
    /// Deletes a cache file that failed validation. Best effort: a read-only file is cleared
    /// first, and a locked or otherwise undeletable file never turns a cache miss into a failure.
    /// </summary>
    private static void DeleteCorruptCache(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);

            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// Writes the model next to the checkout and returns what was written. Requires a
    /// <paramref name="map"/> whose protocol files have been parsed.
    /// </summary>
    internal static ModelCacheBuildResult Save(
        ProtocolCatalog map,
        ProtocolDataOptions options,
        DataRoot dataRoot,
        IReadOnlyDictionary<string, TypeHistory> histories,
        string[] nativeTypes)
    {
        var groups = ProtocolFileGroups.Enumerate(map, dataRoot);
        foreach (var group in groups)
            _ = group.ParsedProtocol;

        var fingerprintBytes = ComputeFingerprintBytes(map, options, dataRoot);
        var fingerprint = Convert.ToHexString(fingerprintBytes).ToLowerInvariant();

        var bytes = new ModelGraphWriter().Write(groups, histories, nativeTypes, fingerprintBytes);

        var directory = DirectoryPath(dataRoot);
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, FileName(fingerprint));
        var temporary = path + ".tmp" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, path, overwrite: true);

        DeleteStaleCaches(directory, path);

        return new ModelCacheBuildResult(
            Path: path,
            Bytes: bytes.LongLength,
            Fingerprint: fingerprint,
            ProtocolFiles: groups.Count,
            TypeHistories: histories.Count);
    }

    /// <summary>
    /// The fingerprint of the data the model is derived from, in the same form the cache file
    /// name carries it. Exposed for the <c>--version</c> data line, which reports the first
    /// bytes of it without touching any <c>protocol.json</c>.
    /// </summary>
    internal static byte[] Fingerprint(ProtocolCatalog map, ProtocolDataOptions options, DataRoot dataRoot) =>
        ComputeFingerprintBytes(map, options, dataRoot);

    /// <summary>
    /// Fingerprint of everything the model depends on: the wire format and model schema
    /// versions, the protocol range, <c>dataPaths.json</c>, the bytes of every in-range
    /// <c>protocol.json</c> (hashed directly, so an edit that keeps the size and the
    /// modification time is still noticed), and the protocol-number-to-file mapping (which a
    /// <c>version.json</c> edit can change without touching any protocol file).
    /// </summary>
    /// <param name="modelSchemaVersion">
    /// Overridable only so a test can prove that a different schema version produces a
    /// different fingerprint. Production code always uses
    /// <see cref="ModelBinaryFormat.ModelSchemaVersion"/>.
    /// </param>
    internal static byte[] ComputeFingerprintBytes(
        ProtocolCatalog map,
        ProtocolDataOptions options,
        DataRoot dataRoot,
        int modelSchemaVersion = ModelBinaryFormat.ModelSchemaVersion)
    {
        var dataPaths = DataPathsHelper.ReadDataPathsBytes(dataRoot);

        Span<byte> buffer = stackalloc byte[8];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        AppendInt32(hash, buffer, ModelBinaryFormat.FormatVersion);
        AppendInt32(hash, buffer, modelSchemaVersion);
        AppendInt32(hash, buffer, options.FromProtocol);
        AppendInt32(hash, buffer, options.ToProtocol);

        AppendInt32(hash, buffer, dataPaths.Length);
        hash.AppendData(dataPaths);

        // Hashing the in-range protocol JSON dominates the fingerprint cost, and the files are
        // independent: digest them in parallel, then fold the digests in path order so the
        // fingerprint stays deterministic.
        var groups = ProtocolFileGroups.Enumerate(map, dataRoot)
            .OrderBy(group => group.RelativePath, StringComparer.Ordinal)
            .ToArray();
        var digests = new byte[groups.Length][];
        Exception? failure = null;

        Parallel.For(0, groups.Length, index =>
        {
            try
            {
                digests[index] = SHA256.HashData(File.ReadAllBytes(groups[index].Path.Value));
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref failure, exception, null);
            }
        });

        if (failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();

        for (var index = 0; index < groups.Length; index++)
        {
            AppendString(hash, buffer, groups[index].RelativePath);
            AppendInt32(hash, buffer, checked((int)new FileInfo(groups[index].Path.Value).Length));
            hash.AppendData(digests[index]);
        }

        foreach (var (protocol, info) in map.Protocols)
        {
            AppendInt32(hash, buffer, protocol);
            AppendString(hash, buffer, info.Path.RelativeTo(dataRoot.DataPath).Value);
        }

        // Half of SHA-256 is ample for "did this checkout change"; the file name stays short.
        return hash.GetHashAndReset()[..ModelBinaryFormat.FingerprintLength];
    }

    private static void AppendInt32(IncrementalHash hash, Span<byte> buffer, int value)
    {
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        hash.AppendData(buffer[..4]);
    }

    private static void AppendString(IncrementalHash hash, Span<byte> buffer, string value)
    {
        var byteCount = System.Text.Encoding.UTF8.GetByteCount(value);
        AppendInt32(hash, buffer, byteCount);
        hash.AppendData(System.Text.Encoding.UTF8.GetBytes(value));
    }

    /// <summary>
    /// Removes older cache files of this checkout. Best effort: a file that another process is
    /// reading is simply not deleted, and a failed delete never fails the build.
    /// </summary>
    private static void DeleteStaleCaches(string directory, string keepPath)
    {
        try
        {
            foreach (var candidate in Directory.EnumerateFiles(
                         directory, FilePrefix + "*" + FileSuffix, SearchOption.TopDirectoryOnly))
            {
                if (string.Equals(candidate, keepPath, StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    File.Delete(candidate);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

