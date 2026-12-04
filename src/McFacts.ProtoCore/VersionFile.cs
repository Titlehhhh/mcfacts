using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TruePath;

namespace ProtoCore;

public class VersionFile
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("minecraftVersion")] public string? MinecraftVersion { get; set; }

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
    /// every <c>version.json</c> up front.
    /// </remarks>
    public static VersionFile Read(AbsolutePath path)
    {
        return Deserialize(File.ReadAllText(path.Value));
    }
}
