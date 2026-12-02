using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
    /// Bumped whenever the wire layout below changes. A cache written by another version is
    /// ignored, never migrated: the model can always be rebuilt from the JSON.
    /// </summary>
    public const int FormatVersion = 1;
}

/// <summary>
/// One unique <c>protocol.json</c> and every catalogue entry that points at it, in
/// protocol-number order. Several protocol numbers share one file, so the file (and its parsed
/// tree) appears once.
/// </summary>
internal sealed class ProtocolFileGroup(AbsolutePath path)
{
    public AbsolutePath Path { get; } = path;

    public string RelativePath { get; } = path.RelativeTo(MinecraftPaths.DataPath).Value;

    public List<ProtocolInfo> Entries { get; } = new();

    public Protodef.ProtodefProtocol? Protocol => Entries.Count == 0 ? null : Entries[0].Protocol;

    /// <summary>First entry's parsed protocol, failing loudly when the file was never parsed.</summary>
    public Protodef.ProtodefProtocol ParsedProtocol =>
        Protocol ?? throw new InvalidOperationException(
            $"Protocol file '{RelativePath}' has no parsed protocol.");
}

internal static class ProtocolFileGroups
{
    public static List<ProtocolFileGroup> Enumerate(ProtocolMap map)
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
                groups.Add(new ProtocolFileGroup(entry.Path));
            }

            groups[index].Entries.Add(entry);
        }

        return groups;
    }
}

/// <summary>
/// A protocol data model restored from the cache: the versioned type histories plus the native
/// type names. The protocol trees the histories point into are attached to the
/// <see cref="ProtocolMap"/> by <see cref="ProtocolModelCache.TryLoad"/>.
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
/// (<c>mcfacts data build-cache</c>); using it is automatic and best effort — a missing,
/// stale, unreadable or corrupt file only costs a normal, uncached load.
/// </para>
/// <para>
/// Invalidation is by fingerprint: the cache file name carries the format version and a hash of
/// everything the model is derived from — <c>dataPaths.json</c>, the size and last-write time
/// of every in-range <c>protocol.json</c>, and the protocol-number-to-file mapping. Contents
/// are not hashed on load: hashing the in-range protocol JSON (about 6 MB here) on every run
/// would cost more than the work the cache saves. A fingerprint that does not match a file is
/// simply not used.
/// </para>
/// </remarks>
internal static class ProtocolModelCache
{
    private const string DirectoryName = ".mcfacts";
    private const string FilePrefix = "model-v";
    private const string FileSuffix = ".bin";
    private const string DataPathsFileName = "dataPaths.json";

    /// <summary>Folder that holds this checkout's cache files.</summary>
    public static string DirectoryPath =>
        Path.Combine(MinecraftPaths.CheckoutRoot.Value, DirectoryName);

    /// <summary>Cache file name for a fingerprint: format version and fingerprint are in the name.</summary>
    public static string FileName(string fingerprint) =>
        $"{FilePrefix}{ModelBinaryFormat.FormatVersion}-{fingerprint}{FileSuffix}";

    /// <summary>
    /// Loads the model from the cache when a cache file matching the current data exists.
    /// On success the parsed protocol trees are attached to <paramref name="map"/> and the
    /// histories are returned; on failure nothing is attached and the caller builds as usual.
    /// </summary>
    internal static bool TryLoad(
        ProtocolMap map,
        ProtocolDataOptions options,
        out CachedProtocolModel model)
    {
        model = null!;

        try
        {
            if (!Directory.Exists(DirectoryPath))
                return false;

            var fingerprintBytes = ComputeFingerprintBytes(map, options);
            var fingerprint = Convert.ToHexString(fingerprintBytes).ToLowerInvariant();
            var path = Path.Combine(DirectoryPath, FileName(fingerprint));
            if (!File.Exists(path))
                return false;

            model = ModelGraphReader.Read(File.ReadAllBytes(path), fingerprintBytes, map);
            return true;
        }
        catch (Exception exception) when (
            exception is IOException
                or InvalidDataException
                or UnauthorizedAccessException
                or NotSupportedException
                or ArgumentException
                or IndexOutOfRangeException)
        {
            // A cache that cannot be read is not an error: the model is rebuilt from the data.
            model = null!;
            return false;
        }
    }

    /// <summary>
    /// Writes the model next to the checkout and returns what was written. Requires a
    /// <paramref name="map"/> whose protocol files have been parsed.
    /// </summary>
    internal static ModelCacheBuildResult Save(
        ProtocolMap map,
        ProtocolDataOptions options,
        IReadOnlyDictionary<string, TypeHistory> histories,
        string[] nativeTypes)
    {
        var groups = ProtocolFileGroups.Enumerate(map);
        foreach (var group in groups)
            _ = group.ParsedProtocol;

        var fingerprintBytes = ComputeFingerprintBytes(map, options);
        var fingerprint = Convert.ToHexString(fingerprintBytes).ToLowerInvariant();

        var bytes = new ModelGraphWriter().Write(groups, histories, nativeTypes, fingerprintBytes);

        var directory = DirectoryPath;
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
    internal static byte[] Fingerprint(ProtocolMap map, ProtocolDataOptions options) =>
        ComputeFingerprintBytes(map, options);

    /// <summary>
    /// Fingerprint of everything the model depends on: the format version, the protocol range,
    /// <c>dataPaths.json</c>, the size and modification time of every in-range
    /// <c>protocol.json</c>, and the protocol-number-to-file mapping (which a
    /// <c>version.json</c> edit can change without touching any protocol file).
    /// </summary>
    private static byte[] ComputeFingerprintBytes(ProtocolMap map, ProtocolDataOptions options)
    {
        var dataPathsPath = (MinecraftPaths.DataPath / DataPathsFileName).Value;
        var dataPaths = File.ReadAllBytes(dataPathsPath);

        Span<byte> buffer = stackalloc byte[8];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        AppendInt32(hash, buffer, ModelBinaryFormat.FormatVersion);
        AppendInt32(hash, buffer, options.FromProtocol);
        AppendInt32(hash, buffer, options.ToProtocol);

        AppendInt32(hash, buffer, dataPaths.Length);
        hash.AppendData(dataPaths);

        foreach (var group in ProtocolFileGroups.Enumerate(map)
                     .OrderBy(group => group.RelativePath, StringComparer.Ordinal))
        {
            var info = new FileInfo(group.Path.Value);
            AppendString(hash, buffer, group.RelativePath);
            AppendInt64(hash, buffer, info.Length);
            AppendInt64(hash, buffer, info.LastWriteTimeUtc.ToFileTimeUtc());
        }

        foreach (var (protocol, info) in map.Protocols)
        {
            AppendInt32(hash, buffer, protocol);
            AppendString(hash, buffer, info.Path.RelativeTo(MinecraftPaths.DataPath).Value);
        }

        // Half of SHA-256 is ample for "did this checkout change"; the file name stays short.
        return hash.GetHashAndReset()[..16];
    }

    private static void AppendInt32(IncrementalHash hash, Span<byte> buffer, int value)
    {
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        hash.AppendData(buffer[..4]);
    }

    private static void AppendInt64(IncrementalHash hash, Span<byte> buffer, long value)
    {
        System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
        hash.AppendData(buffer[..8]);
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

