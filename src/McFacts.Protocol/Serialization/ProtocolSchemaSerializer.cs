using System;
using System.Collections.Generic;
using System.Globalization;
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
        IReadOnlyDictionary<ProtocolRange, ProtodefType?> history,
        ProtocolRange supportedRange)
    {
        var json = new JsonObject();
        foreach (var (range, type) in history)
            json[range.ToString()] = type?.ToJsonNode();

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
        for (var i = 0; i < obj.Count; i++)
        {
            var node = obj.GetAt(i);
            var newKey = AliasKey(node.Key, supportedRange);
            if (newKey != node.Key)
                obj.SetAt(i, newKey, node.Value?.DeepClone());
        }
    }

    private static string AliasKey(string key, ProtocolRange supportedRange)
    {
        if (!TryParseRange(key, out var from, out var to))
            return key;

        var fromLabel = from == supportedRange.From ? "first" : from.ToString(CultureInfo.InvariantCulture);

        if (from == to)
        {
            if (from == supportedRange.From) return "first";
            return to == supportedRange.To ? "last" : fromLabel;
        }

        var toLabel = to == supportedRange.To ? "last" : to.ToString(CultureInfo.InvariantCulture);
        return $"{fromLabel}-{toLabel}";
    }

    private static bool TryParseRange(string key, out int from, out int to)
    {
        var separator = key.IndexOf('-', StringComparison.Ordinal);
        if (separator < 0)
        {
            var parsed = int.TryParse(
                key, NumberStyles.None, CultureInfo.InvariantCulture, out from);
            to = from;
            return parsed;
        }

        if (!int.TryParse(key[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out from))
        {
            to = 0;
            return false;
        }

        return int.TryParse(key[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out to);
    }
}
