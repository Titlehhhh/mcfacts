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

    public static VersionFile Read(AbsolutePath path)
    {
        try
        {
            return Deserialize(File.ReadAllText(path.Value));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProtocolLoadException(
                $"Failed to read '{path.Value}': {exception.Message}", exception);
        }
        catch (JsonException exception)
        {
            throw new ProtocolLoadException(
                $"Failed to parse '{path.Value}': {exception.Message}", exception);
        }
    }
}
