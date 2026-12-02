using System.Text.Json;
using System.Text.Json.Serialization;
using TruePath;

namespace ProtoCore;

public class VersionFile
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("minecraftVersion")] public string? MinecraftVersion { get; set; }
    [JsonPropertyName("majorVersion")] public string? MajorVersion { get; set; }
    [JsonPropertyName("releaseType")] public string? ReleaseType { get; set; }

    public static VersionFile Deserialize(string json)
    {
        return JsonSerializer.Deserialize(json, ProtoCoreJsonContext.Default.VersionFile)!;
    }

    /// <summary>
    /// Reads one <c>version.json</c> from the checkout.
    /// </summary>
    /// <remarks>
    /// The file is a handful of bytes on local disk, so it is read into a string and parsed
    /// synchronously: the async file and async streaming paths in <c>System.Text.Json</c> cost a
    /// one-off tens of milliseconds on their first use in a process, and the catalogue reads
    /// every <c>version.json</c> up front. The result is still delivered as a task, so callers
    /// are unaffected; only the exception timing changes (a failure surfaces at the call instead
    /// of through the returned task).
    /// </remarks>
    public static Task<VersionFile> DeserializeAsync(AbsolutePath path)
    {
        return Task.FromResult(Deserialize(File.ReadAllText(path.Value)));
    }


    public static async Task<VersionFile> DeserializeAsync(Stream stream)
    {
        return (await JsonSerializer.DeserializeAsync(stream, ProtoCoreJsonContext.Default.VersionFile))!;
    }
}