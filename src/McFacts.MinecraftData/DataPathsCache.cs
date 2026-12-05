using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace MinecraftData;

public sealed class DataPathsCache
{
    private readonly DataRoot _dataRoot;
    private readonly Lock _gate = new();

    private string? _cachedPath;
    private DateTime _cachedWriteTime;
    private long _cachedLength;
    private DataPaths? _cached;

    public DataPathsCache(DataRoot dataRoot) => _dataRoot = dataRoot;

    public FrozenDictionary<string, VersionData> ReadDataPaths()
    {
        var paths = Read(out var path);

        return paths.PC is null
            ? throw new ProtocolDataException($"'{path}' has no 'pc' object.")
            : paths.PC.ToFrozenDictionary();
    }

    public FrozenDictionary<string, VersionData> ReadBedrockDataPaths()
    {
        var paths = Read(out var path);

        return paths.Bedrock is null
            ? throw new ProtocolDataException($"'{path}' has no 'bedrock' object.")
            : paths.Bedrock.ToFrozenDictionary();
    }

    private DataPaths Read(out string path)
    {
        path = FindDataPathsFile();

        var info = new FileInfo(path);
        var writeTime = Timestamp(path, () => info.LastWriteTimeUtc);
        var length = Timestamp(path, () => info.Length);

        lock (_gate)
        {
            if (_cached is not null
                && string.Equals(_cachedPath, path, StringComparison.Ordinal)
                && _cachedWriteTime == writeTime
                && _cachedLength == length)
                return _cached;
        }

        var loaded = Load(path);

        lock (_gate)
        {
            _cachedPath = path;
            _cachedWriteTime = writeTime;
            _cachedLength = length;
            _cached = loaded;
        }

        return loaded;
    }

    private static T Timestamp<T>(string path, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProtocolDataException($"Failed to read '{path}': {exception.Message}", exception);
        }
    }

    private static DataPaths Load(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);

            return JsonSerializer.Deserialize(bytes, MinecraftDataJsonContext.Default.DataPaths)
                   ?? throw new ProtocolDataException($"'{path}' did not contain a JSON object.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ProtocolDataException($"Failed to read '{path}': {exception.Message}", exception);
        }
    }

    private string FindDataPathsFile()
    {
        var directory = _dataRoot.DataPath.Value;

        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProtocolDataException(
                $"Failed to read the directory '{directory}': {exception.Message}", exception);
        }

        foreach (var entry in entries)
        {
            if (string.Equals(
                    Path.GetFileName(entry),
                    DataRoot.DataPathsFileName,
                    StringComparison.OrdinalIgnoreCase))
                return entry;
        }

        return Path.Combine(directory, DataRoot.DataPathsFileName);
    }
}
