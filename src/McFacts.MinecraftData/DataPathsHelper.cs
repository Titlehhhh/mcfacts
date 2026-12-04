using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.IO;
using System.Text.Json;

namespace MinecraftData;

public static class DataPathsHelper
{
    /// <summary>
    /// The <c>dataPaths.json</c> file name inside the <c>data/</c> folder.
    /// </summary>
    private const string DataPathsFileName = "dataPaths.json";

    // A checkout is read at most once per process: the catalogue loader and the entity-type
    // loader ask for the same mapping, and the model fingerprint hashes the same bytes. Keyed by
    // the resolved data folder so two checkouts open in one process never share an entry.
    private static readonly ConcurrentDictionary<string, DataPaths> Parsed = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, byte[]> Bytes = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the PC section of <c>dataPaths.json</c> from the given checkout.
    /// </summary>
    /// <remarks>
    /// The file is a few dozen kilobytes on local disk, the result is memoised for the process,
    /// and the read runs synchronously into one buffer: the async file and async streaming paths
    /// cost several tens of milliseconds on their first use in a process, which is pure warm-up
    /// for a single small file. Deserialization uses source-generated metadata
    /// (<see cref="MinecraftDataJsonContext"/>) so no reflection-built metadata is paid either.
    /// </remarks>
    /// <exception cref="ProtocolDataException">The file is missing, unreadable or has no <c>pc</c> object.</exception>
    public static FrozenDictionary<string, VersionData> ReadDataPaths(DataRoot dataRoot)
    {
        var paths = Read(dataRoot);

        return paths.PC is null
            ? throw new ProtocolDataException(
                $"'{DataPathOf(dataRoot)}' has no 'pc' object.")
            : paths.PC.ToFrozenDictionary();
    }

    /// <summary>
    /// Reads the Bedrock section of <c>dataPaths.json</c> from the given checkout.
    /// </summary>
    /// <exception cref="ProtocolDataException">The file is missing, unreadable or has no <c>bedrock</c> object.</exception>
    public static FrozenDictionary<string, VersionData> ReadBedrockDataPaths(DataRoot dataRoot)
    {
        var paths = Read(dataRoot);

        return paths.Bedrock is null
            ? throw new ProtocolDataException(
                $"'{DataPathOf(dataRoot)}' has no 'bedrock' object.")
            : paths.Bedrock.ToFrozenDictionary();
    }

    /// <summary>
    /// The raw bytes of <c>dataPaths.json</c>, memoised for the process. The model cache
    /// fingerprint hashes these bytes, so it reuses the read the catalogue loader already paid
    /// for instead of touching the file a second time.
    /// </summary>
    public static byte[] ReadDataPathsBytes(DataRoot dataRoot) =>
        Bytes.GetOrAdd(DataPathOf(dataRoot), path => File.ReadAllBytes(path));

    private static string DataPathOf(DataRoot dataRoot) =>
        (dataRoot.DataPath / DataPathsFileName).Value;

    private static DataPaths Read(DataRoot dataRoot) =>
        Parsed.GetOrAdd(DataPathOf(dataRoot), path =>
        {
            var bytes = Bytes.GetOrAdd(path, candidate => File.ReadAllBytes(candidate));

            return JsonSerializer.Deserialize(bytes, MinecraftDataJsonContext.Default.DataPaths)
                   ?? throw new ProtocolDataException($"'{path}' did not contain a JSON object.");
        });
}
