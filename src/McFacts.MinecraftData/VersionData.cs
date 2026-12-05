using System.Text.Json.Serialization;

namespace MinecraftData;

public class VersionData
{
    [JsonPropertyName("entities")]
    public string? Entities { get; set; }

    [JsonPropertyName("protocol")]
    public string? Protocol { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }
}
