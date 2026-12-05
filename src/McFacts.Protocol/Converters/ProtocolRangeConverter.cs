using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using McFacts.Protocol.Repository;

namespace McFacts.Protocol.Converters;

public sealed class ProtocolRangeJsonConverter : JsonConverter<ProtocolRange>
{
    public override ProtocolRange Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("ProtocolRange must be a string");

        return Parse(reader.GetString()!);
    }

    public override void Write(
        Utf8JsonWriter writer,
        ProtocolRange value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString());
    }

    public override ProtocolRange ReadAsPropertyName(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        return Parse(reader.GetString()!);
    }

    public override void WriteAsPropertyName(
        Utf8JsonWriter writer,
        ProtocolRange value,
        JsonSerializerOptions options)
    {
        writer.WritePropertyName(value.ToString());
    }

    private static ProtocolRange Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new JsonException("ProtocolRange string is empty");

        if (!text.Contains('-'))
        {
            if (!TryParseVersion(text, out var v))
                throw new JsonException($"Invalid ProtocolRange: {text}");

            return new ProtocolRange(v, v);
        }

        var parts = text.Split('-', 2);
        if (parts.Length != 2
            || !TryParseVersion(parts[0], out var from)
            || !TryParseVersion(parts[1], out var to))
            throw new JsonException($"Invalid ProtocolRange: {text}");

        return new ProtocolRange(from, to);
    }

    private static bool TryParseVersion(string text, out int version) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out version);
}
