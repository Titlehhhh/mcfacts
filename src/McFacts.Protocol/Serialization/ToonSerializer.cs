using System.Text.Json.Nodes;

namespace McFacts.Protocol.Serialization;

public static class ToonSerializer
{
    public static string Encode(JsonNode? json) => ToonWriter.Encode(json);
}
