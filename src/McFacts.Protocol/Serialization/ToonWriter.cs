using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace McFacts.Protocol.Serialization;

/// <summary>
/// Minimal TOON encoder that reproduces the byte-for-byte output of the encoder this replaced
/// for the mcfacts payloads: inline arrays, list arrays, tabular arrays, objects and scalars.
/// </summary>
internal static class ToonWriter
{
    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.Default;

    public static string Encode(JsonNode? root)
    {
        var sb = new StringBuilder();
        switch (KindOf(root))
        {
            case JsonValueKind.Object:
                WriteObject((JsonObject)root!, 0, sb);
                break;
            case JsonValueKind.Array:
                WriteArrayBody((JsonArray)root!, 0, sb, indentAlreadyWritten: true);
                break;
            case JsonValueKind.Null:
                sb.Append("null\n");
                break;
            default:
                sb.Append(FormatScalar(root)).Append('\n');
                break;
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static void WriteObject(JsonObject obj, int indent, StringBuilder sb)
    {
        foreach (var prop in obj)
            WriteProperty(prop.Key, prop.Value, indent, sb);
    }

    private static void WriteProperty(string key, JsonNode? value, int indent, StringBuilder sb)
    {
        sb.Append(' ', indent).Append(EncodeKey(key));
        switch (KindOf(value))
        {
            case JsonValueKind.Array:
                WriteArrayBody((JsonArray)value!, indent, sb, indentAlreadyWritten: true);
                break;
            case JsonValueKind.Object:
                sb.Append(':').Append('\n');
                WriteObject((JsonObject)value!, indent + 2, sb);
                break;
            default:
                sb.Append(": ").Append(FormatScalar(value)).Append('\n');
                break;
        }
    }

    // Writes "[N]...:" and whatever follows it. `indent` is the indentation of the line the header
    // sits on; children are written at indent + 2.
    private static void WriteArrayBody(JsonArray array, int indent, StringBuilder sb, bool indentAlreadyWritten)
    {
        var length = array.Count;
        var fields = TryGetTabularFields(array, out var f) ? f : null;

        if (!indentAlreadyWritten)
            sb.Append(' ', indent);

        sb.Append('[').Append(length.ToString(CultureInfo.InvariantCulture)).Append(']');
        if (fields is not null)
        {
            sb.Append('{');
            for (var i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(EncodeKey(fields[i]));
            }

            sb.Append('}');
        }

        sb.Append(':');

        var childIndent = indent + 2;

        if (length == 0)
        {
            sb.Append('\n');
            return;
        }

        if (fields is null && AllPrimitive(array))
        {
            sb.Append(' ');
            var first = true;
            foreach (var item in array)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(FormatScalar(item));
            }

            sb.Append('\n');
            return;
        }

        sb.Append('\n');

        if (fields is not null)
        {
            foreach (var item in array)
            {
                sb.Append(' ', childIndent);
                var first = true;
                foreach (var field in fields)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(FormatScalar(((JsonObject)item!)[field]));
                }

                sb.Append('\n');
            }

            return;
        }

        foreach (var item in array)
            WriteListItem(item, childIndent, sb);
    }

    private static void WriteListItem(JsonNode? item, int indent, StringBuilder sb)
    {
        switch (KindOf(item))
        {
            case JsonValueKind.Object:
            {
                var start = sb.Length;
                WriteObject((JsonObject)item!, indent + 2, sb);
                // Replace the first property's leading indentation with "- ".
                if (sb.Length > start)
                {
                    var prefix = indent + 2;
                    sb.Remove(start, prefix);
                    sb.Insert(start, new string(' ', indent) + "- ");
                }
                else
                {
                    sb.Append(' ', indent).Append("-\n");
                }

                break;
            }
            case JsonValueKind.Array:
                sb.Append(' ', indent).Append("- ");
                WriteArrayBody((JsonArray)item!, indent, sb, indentAlreadyWritten: true);
                break;
            default:
                sb.Append(' ', indent).Append("- ").Append(FormatScalar(item)).Append('\n');
                break;
        }
    }

    private static bool AllPrimitive(JsonArray array)
    {
        foreach (var item in array)
            if (KindOf(item) is JsonValueKind.Object or JsonValueKind.Array)
                return false;
        return true;
    }

    private static bool TryGetTabularFields(JsonArray array, out string[] fields)
    {
        fields = Array.Empty<string>();
        if (array.Count == 0) return false;

        string[]? keys = null;
        foreach (var item in array)
        {
            if (item is not JsonObject obj) return false;

            var current = new List<string>();
            foreach (var prop in obj)
            {
                if (KindOf(prop.Value) is JsonValueKind.Object or JsonValueKind.Array) return false;
                current.Add(prop.Key);
            }

            if (current.Count == 0) return false;
            if (keys is null) keys = current.ToArray();
            else if (!keys.AsSpan().SequenceEqual(current.ToArray())) return false;
        }

        fields = keys!;
        return true;
    }

    private static JsonValueKind KindOf(JsonNode? node) => node switch
    {
        null => JsonValueKind.Null,
        JsonObject => JsonValueKind.Object,
        JsonArray => JsonValueKind.Array,
        JsonValue value => value.GetValueKind(),
        _ => throw new JsonException($"Unexpected {node.GetType().Name} in a TOON position.")
    };

    private static string FormatScalar(JsonNode? node) =>
        KindOf(node) switch
        {
            JsonValueKind.Null => "null",
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => node!.ToJsonString(),
            JsonValueKind.String => EncodeString(((JsonValue)node!).GetValue<string>()),
            _ => throw new JsonException($"Unexpected {KindOf(node)} in a TOON scalar position.")
        };

    private static string EncodeKey(string key) => EncodeString(key);

    private static string EncodeString(string value)
    {
        var escaped = JsonEncodedText.Encode(value, Encoder).ToString();
        if (NeedsQuotes(value) || !escaped.Equals(value, StringComparison.Ordinal))
            return "\"" + escaped + "\"";
        return value;
    }

    private static bool NeedsQuotes(string value)
    {
        if (value.Length == 0) return true;
        if (value is "true" or "false" or "null") return true;
        if (IsNumericLike(value)) return true;
        if (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1])) return true;
        if (value[0] == '-' && (value.Length == 1 || value[1] == ' ')) return true;

        foreach (var ch in value)
        {
            switch (ch)
            {
                case ',':
                case ':':
                case '"':
                case '\\':
                case '[':
                case ']':
                case '{':
                case '}':
                case '\n':
                case '\r':
                case '\t':
                    return true;
            }
        }

        return false;
    }

    private static bool IsNumericLike(string value)
    {
        var i = 0;
        if (value[i] is '+' or '-') i++;
        var digits = 0;
        while (i < value.Length && char.IsDigit(value[i])) { i++; digits++; }
        if (i < value.Length && value[i] == '.')
        {
            i++;
            while (i < value.Length && char.IsDigit(value[i])) { i++; digits++; }
        }

        if (digits == 0) return false;
        if (i == value.Length) return true;
        if (value[i] is 'e' or 'E')
        {
            i++;
            if (i < value.Length && value[i] is '+' or '-') i++;
            var expDigits = 0;
            while (i < value.Length && char.IsDigit(value[i])) { i++; expDigits++; }
            if (expDigits == 0) return false;
        }

        return i == value.Length;
    }
}
