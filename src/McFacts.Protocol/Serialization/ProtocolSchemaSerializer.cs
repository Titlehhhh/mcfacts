using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using McFacts.Protocol.Repository;
using Protodef;

namespace McFacts.Protocol.Serialization;

public static class ProtocolSchemaSerializer
{
    public static JsonNode ToJsonNode(
        Dictionary<ProtocolRange, ProtodefType?> history,
        ProtocolRange supportedRange)
    {
        // The history is a version-range-to-type map. Range keys serialize as their string form
        // (the old ProtocolRangeJsonConverter did the same) and the value is the ProtoDef node.
        var json = new JsonObject();
        foreach (var (range, type) in history)
            json[range.ToString()] = ProtodefJsonWriter.ToNode(type);

        ApplyVersionAliases(json, supportedRange);
        return json;
    }

    public static string Serialize(JsonNode json, OutputFormat format)
    {
        if (format == OutputFormat.Toon)
            return ToonSerializer.Encode(json);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
               {
                   Indented = true,
                   Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
               }))
        {
            json.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static void ApplyVersionAliases(JsonObject obj, ProtocolRange supportedRange)
    {
        var first = supportedRange.From.ToString();
        var last = supportedRange.To.ToString();

        for (var i = 0; i < obj.Count; i++)
        {
            var node = obj.GetAt(i);
            var newKey = node.Key.Replace(first, "first").Replace(last, "last");
            if (newKey != node.Key)
                obj.SetAt(i, newKey, node.Value?.DeepClone());
        }
    }
}
