using System.Text.Json;
using System.Text.Json.Nodes;

namespace McFacts.Protocol.Serialization;

public static class ToonSerializer
{
    public static string Encode(JsonNode? json)
    {
        using var document = JsonDocument.Parse(json?.ToJsonString() ?? "null");
        return ToonWriter.Encode(document.RootElement);
    }
}
