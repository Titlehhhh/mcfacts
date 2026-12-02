using System.Collections.Frozen;
using System.Text.Json;

namespace MinecraftData;

public static class DataPathsHelper
{
    /// <summary>
    /// The <c>dataPaths.json</c> file name inside the <c>data/</c> folder.
    /// </summary>
    private const string DataPathsFileName = "dataPaths.json";

    public static Task<FrozenDictionary<string, VersionData>> GetPCDataPathsAsync()
    {
        return Task.FromResult(Read().PC.ToFrozenDictionary());
    }

    public static Task<FrozenDictionary<string, VersionData>> GetBedrockDataPathsAsync()
    {
        return Task.FromResult(Read().Bedrock.ToFrozenDictionary());
    }

    /// <summary>
    /// Reads <c>dataPaths.json</c> from the resolved checkout.
    /// </summary>
    /// <remarks>
    /// The file is a few dozen kilobytes on local disk, and a process reads it once, so the read
    /// runs synchronously into one buffer: the async file and async streaming paths cost several
    /// tens of milliseconds on their first use in a process, which is pure warm-up for a single
    /// small file. Deserialization uses source-generated metadata
    /// (<see cref="MinecraftDataJsonContext"/>) so no reflection-built metadata is paid either.
    /// </remarks>
    private static DataPaths Read()
    {
        var path = MinecraftPaths.DataPath / DataPathsFileName;

        var bytes = File.ReadAllBytes(path.Value);

        var deserialized = JsonSerializer.Deserialize(bytes, MinecraftDataJsonContext.Default.DataPaths);

        return deserialized ?? throw new InvalidDataException($"'{path}' did not contain a JSON object.");
    }
}
