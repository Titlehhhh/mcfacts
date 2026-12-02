using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace McFacts.Protocol.Serialization;

/// <summary>
/// Minimal TOON encoder that reproduces the byte-for-byte output of the encoder this replaced
/// for the mcfacts payloads: inline arrays, list arrays, tabular arrays, objects and scalars.
/// </summary>
internal static class ToonWriter
{
    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.Default;

    public static string Encode(JsonElement root)
    {
        var sb = new StringBuilder();
        switch (root.ValueKind)
        {
            case JsonValueKind.Object:
                WriteObject(root, 0, sb);
                break;
            case JsonValueKind.Array:
                WriteArrayBody(root, 0, sb, indentAlreadyWritten: true);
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

    private static void WriteObject(JsonElement obj, int indent, StringBuilder sb)
    {
        foreach (var prop in obj.EnumerateObject())
            WriteProperty(prop.Name, prop.Value, indent, sb);
    }

    private static void WriteProperty(string key, JsonElement value, int indent, StringBuilder sb)
    {
        sb.Append(' ', indent).Append(EncodeKey(key));
        switch (value.ValueKind)
        {
            case JsonValueKind.Array:
                WriteArrayBody(value, indent, sb, indentAlreadyWritten: true);
                break;
            case JsonValueKind.Object:
                sb.Append(':').Append('\n');
                WriteObject(value, indent + 2, sb);
                break;
            default:
                sb.Append(": ").Append(FormatScalar(value)).Append('\n');
                break;
        }
    }

    private static void WriteValueAfterColon(JsonElement value, int indent, StringBuilder sb)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                sb.Append('\n');
                WriteObject(value, indent + 2, sb);
                break;
            case JsonValueKind.Array:
                WriteArrayBody(value, indent, sb, indentAlreadyWritten: true);
                break;
            default:
                sb.Append(' ').Append(FormatScalar(value)).Append('\n');
                break;
        }
    }

    // Writes "[N]...:" and whatever follows it. `indent` is the indentation of the line the header
    // sits on; children are written at indent + 2.
    private static void WriteArrayBody(JsonElement array, int indent, StringBuilder sb, bool indentAlreadyWritten)
    {
        var length = array.GetArrayLength();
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
            foreach (var item in array.EnumerateArray())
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
            foreach (var item in array.EnumerateArray())
            {
                sb.Append(' ', childIndent);
                var first = true;
                foreach (var field in fields)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(FormatScalar(item.GetProperty(field)));
                }

                sb.Append('\n');
            }

            return;
        }

        foreach (var item in array.EnumerateArray())
            WriteListItem(item, childIndent, sb);
    }

    private static void WriteListItem(JsonElement item, int indent, StringBuilder sb)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.Object:
            {
                var start = sb.Length;
                WriteObject(item, indent + 2, sb);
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
                WriteArrayBody(item, indent, sb, indentAlreadyWritten: true);
                break;
            default:
                sb.Append(' ', indent).Append("- ").Append(FormatScalar(item)).Append('\n');
                break;
        }
    }

    private static bool AllPrimitive(JsonElement array)
    {
        foreach (var item in array.EnumerateArray())
            if (item.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                return false;
        return true;
    }

    private static bool TryGetTabularFields(JsonElement array, out string[] fields)
    {
        fields = Array.Empty<string>();
        var length = array.GetArrayLength();
        if (length == 0) return false;

        string[]? keys = null;
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) return false;

            var current = new List<string>();
            foreach (var prop in item.EnumerateObject())
            {
                if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return false;
                current.Add(prop.Name);
            }

            if (current.Count == 0) return false;
            if (keys is null) keys = current.ToArray();
            else if (!keys.AsSpan().SequenceEqual(current.ToArray())) return false;
        }

        fields = keys!;
        return true;
    }

    private static string FormatScalar(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Null => "null",
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => EncodeString(value.GetString()!),
            _ => throw new JsonException($"Unexpected {value.ValueKind} in a TOON scalar position.")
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
