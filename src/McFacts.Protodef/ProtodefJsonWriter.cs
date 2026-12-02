using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

/// <summary>
/// Writes a ProtoDef type tree to JSON without the reflection-based serializer. The shapes match
/// the old <see cref="Converters.ProtodefTypeConverter"/> output byte for byte: primitives are
/// bare strings, everything else is a two-element array <c>[name, payload]</c>.
/// </summary>
internal static class ProtodefJsonWriter
{
    public static string ToJson(ProtodefType type)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            Write(writer, type);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static void Write(Utf8JsonWriter writer, ProtodefType? value)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        switch (value)
        {
            case ProtodefVarInt:
                writer.WriteStringValue("varint");
                return;
            case ProtodefVarLong:
                writer.WriteStringValue("varlong");
                return;
            case ProtodefVoid:
                writer.WriteStringValue("void");
                return;
            case ProtodefString:
                writer.WriteStringValue("string");
                return;
            case ProtodefBool:
                writer.WriteStringValue("bool");
                return;
            case ProtodefCustomType custom:
                writer.WriteStringValue(custom.Name);
                return;
            case ProtodefNumericType numeric:
                writer.WriteStringValue(numeric.ProtodefName);
                return;
        }

        writer.WriteStartArray();

        switch (value)
        {
            case ProtodefBitField bitField:
                writer.WriteStringValue("bitfield");
                writer.WriteStartArray();
                foreach (var node in bitField)
                    WriteBitFieldNode(writer, node);
                writer.WriteEndArray();
                break;
            case ProtodefBitFlags bitFlags:
                writer.WriteStringValue("bitflags");
                WriteBitFlags(writer, bitFlags);
                break;
            case ProtodefBuffer buffer:
                writer.WriteStringValue("buffer");
                WriteBuffer(writer, buffer);
                break;
            case ProtodefMapper mapper:
                writer.WriteStringValue("mapper");
                WriteMapper(writer, mapper);
                break;
            case ProtodefArray array:
                writer.WriteStringValue("array");
                WriteArray(writer, array);
                break;
            case ProtodefPrefixedString prefixed:
                writer.WriteStringValue("pstring");
                writer.WriteStartObject();
                writer.WritePropertyName("countType");
                Write(writer, prefixed.CountType);
                writer.WriteEndObject();
                break;
            case ProtodefCustomSwitch customSwitch:
                writer.WriteStringValue(customSwitch.Owner);
                WriteSwitch(writer, customSwitch);
                break;
            case ProtodefSwitch sw:
                writer.WriteStringValue("switch");
                WriteSwitch(writer, sw);
                break;
            case ProtodefTopBitSetTerminatedArray topBitSet:
                writer.WriteStringValue("topBitSetTerminatedArray");
                writer.WriteStartObject();
                writer.WritePropertyName("type");
                Write(writer, topBitSet.Type);
                writer.WriteEndObject();
                break;
            case ProtodefOption option:
                writer.WriteStringValue("option");
                Write(writer, option.Type);
                break;
            case ProtodefContainer container:
                writer.WriteStringValue("container");
                writer.WriteStartArray();
                foreach (var field in container.Fields)
                    WriteField(writer, field);
                writer.WriteEndArray();
                break;
            case ProtodefRegistryEntryHolder holder:
                writer.WriteStringValue("registryEntryHolder");
                writer.WriteStartObject();
                writer.WriteString("baseName", holder.BaseName);
                writer.WritePropertyName("otherwise");
                WriteField(writer, holder.Otherwise);
                writer.WriteEndObject();
                break;
            case ProtodefRegistryEntryHolderSet holderSet:
                writer.WriteStringValue("registryEntryHolderSet");
                writer.WriteStartObject();
                writer.WritePropertyName("base");
                WriteField(writer, holderSet.Base);
                writer.WritePropertyName("otherwise");
                WriteField(writer, holderSet.Otherwise);
                writer.WriteEndObject();
                break;
            case ProtodefLoop loop:
                writer.WriteStringValue(loop.LoopName);
                writer.WriteStartObject();
                writer.WriteNumber("endVal", loop.EndValue);
                writer.WritePropertyName("type");
                Write(writer, loop.Type);
                writer.WriteEndObject();
                break;
            default:
                throw new NotSupportedException(
                    $"Don't know how to serialize protodef type of runtime type {value.GetType().FullName}");
        }

        writer.WriteEndArray();
    }

    private static void WriteField(Utf8JsonWriter writer, ProtodefContainerField field)
    {
        writer.WriteStartObject();
        if (field.WireIndex is { } wireIndex)
            writer.WriteNumber("wireIndex", wireIndex);
        if (field.Anon is { } anon)
            writer.WriteBoolean("anon", anon);
        if (field.Name is not null)
            writer.WriteString("name", field.Name);
        writer.WritePropertyName("type");
        Write(writer, field.Type);
        writer.WriteEndObject();
    }

    private static void WriteBitFieldNode(Utf8JsonWriter writer, ProtodefBitFieldNode node)
    {
        writer.WriteStartObject();
        writer.WriteString("name", node.Name);
        writer.WriteNumber("size", node.Size);
        writer.WriteBoolean("signed", node.Signed);
        writer.WriteEndObject();
    }

    private static void WriteBitFlags(Utf8JsonWriter writer, ProtodefBitFlags flags)
    {
        writer.WriteStartObject();
        writer.WriteString("type", flags.Type);
        writer.WritePropertyName("flags");
        writer.WriteStartArray();
        foreach (var flag in flags.Flags)
        {
            if (flag is string text)
                writer.WriteStringValue(text);
            else
                throw new JsonException(
                    $"Flag must be a string, but got {flag?.GetType().Name ?? "null"}");
        }

        writer.WriteEndArray();
        if (flags.Big)
            writer.WriteBoolean("big", true);
        if (flags.Shift != 0)
            writer.WriteNumber("shift", flags.Shift);
        writer.WriteEndObject();
    }

    private static void WriteBuffer(Utf8JsonWriter writer, ProtodefBuffer buffer)
    {
        writer.WriteStartObject();
        if (buffer.CountType is not null)
        {
            writer.WritePropertyName("countType");
            Write(writer, buffer.CountType);
        }

        if (buffer.Count is not null)
        {
            writer.WritePropertyName("count");
            WriteCount(writer, buffer.Count);
        }

        if (buffer.Rest is { } rest)
            writer.WriteBoolean("rest", rest);
        writer.WriteEndObject();
    }

    private static void WriteArray(Utf8JsonWriter writer, ProtodefArray array)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("type");
        Write(writer, array.Type);
        if (array.CountType is not null)
        {
            writer.WritePropertyName("countType");
            Write(writer, array.CountType);
        }

        if (array.Count is not null)
        {
            writer.WritePropertyName("count");
            WriteCount(writer, array.Count);
        }

        writer.WriteEndObject();
    }

    private static void WriteMapper(Utf8JsonWriter writer, ProtodefMapper mapper)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("type");
        Write(writer, mapper.Type);
        writer.WritePropertyName("mappings");
        writer.WriteStartObject();
        foreach (var (key, value) in mapper.Mappings)
            writer.WriteString(key, value);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteSwitch(Utf8JsonWriter writer, ProtodefSwitch sw)
    {
        writer.WriteStartObject();
        writer.WriteString("compareTo", sw.CompareTo);
        if (sw.CompareToValue is not null)
            writer.WriteString("compareToValue", sw.CompareToValue);
        if (sw.Fields is not null)
        {
            writer.WritePropertyName("fields");
            writer.WriteStartObject();
            foreach (var (key, value) in sw.Fields)
            {
                writer.WritePropertyName(key);
                Write(writer, value);
            }

            writer.WriteEndObject();
        }

        if (sw.Default is not null)
        {
            writer.WritePropertyName("default");
            Write(writer, sw.Default);
        }

        writer.WriteEndObject();
    }

    private static void WriteCount(Utf8JsonWriter writer, object count)
    {
        switch (count)
        {
            case int value:
                writer.WriteNumberValue(value);
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            default:
                throw new JsonException($"Unsupported type {count.GetType()} for Count");
        }
    }

    // ---- JsonNode form (used to compose the schema payload) --------------------------------

    private static void AddNode(JsonArray array, JsonNode? node) => array.Add(node);

    public static JsonNode? ToNode(ProtodefType? value)
    {
        if (value is null)
            return null;

        switch (value)
        {
            case ProtodefVarInt:
                return JsonValue.Create("varint");
            case ProtodefVarLong:
                return JsonValue.Create("varlong");
            case ProtodefVoid:
                return JsonValue.Create("void");
            case ProtodefString:
                return JsonValue.Create("string");
            case ProtodefBool:
                return JsonValue.Create("bool");
            case ProtodefCustomType custom:
                return JsonValue.Create(custom.Name);
            case ProtodefNumericType numeric:
                return JsonValue.Create(numeric.ProtodefName);
        }

        var wrapper = new JsonArray();

        switch (value)
        {
            case ProtodefBitField bitField:
                AddNode(wrapper, JsonValue.Create("bitfield"));
                var bitFieldNodes = new JsonArray();
                foreach (var node in bitField)
                    AddNode(bitFieldNodes, BitFieldNode(node));
                AddNode(wrapper, bitFieldNodes);
                break;
            case ProtodefBitFlags bitFlags:
                AddNode(wrapper, JsonValue.Create("bitflags"));
                AddNode(wrapper, BitFlagsNode(bitFlags));
                break;
            case ProtodefBuffer buffer:
                AddNode(wrapper, JsonValue.Create("buffer"));
                AddNode(wrapper, BufferNode(buffer));
                break;
            case ProtodefMapper mapper:
                AddNode(wrapper, JsonValue.Create("mapper"));
                AddNode(wrapper, MapperNode(mapper));
                break;
            case ProtodefArray array:
                AddNode(wrapper, JsonValue.Create("array"));
                AddNode(wrapper, ArrayNode(array));
                break;
            case ProtodefPrefixedString prefixed:
                AddNode(wrapper, JsonValue.Create("pstring"));
                AddNode(wrapper, new JsonObject { ["countType"] = ToNode(prefixed.CountType) });
                break;
            case ProtodefCustomSwitch customSwitch:
                AddNode(wrapper, JsonValue.Create(customSwitch.Owner));
                AddNode(wrapper, SwitchNode(customSwitch));
                break;
            case ProtodefSwitch sw:
                AddNode(wrapper, JsonValue.Create("switch"));
                AddNode(wrapper, SwitchNode(sw));
                break;
            case ProtodefTopBitSetTerminatedArray topBitSet:
                AddNode(wrapper, JsonValue.Create("topBitSetTerminatedArray"));
                AddNode(wrapper, new JsonObject { ["type"] = ToNode(topBitSet.Type) });
                break;
            case ProtodefOption option:
                AddNode(wrapper, JsonValue.Create("option"));
                AddNode(wrapper, ToNode(option.Type));
                break;
            case ProtodefContainer container:
                AddNode(wrapper, JsonValue.Create("container"));
                var fields = new JsonArray();
                foreach (var field in container.Fields)
                    AddNode(fields, FieldNode(field));
                AddNode(wrapper, fields);
                break;
            case ProtodefRegistryEntryHolder holder:
                AddNode(wrapper, JsonValue.Create("registryEntryHolder"));
                AddNode(wrapper, new JsonObject
                {
                    ["baseName"] = JsonValue.Create(holder.BaseName),
                    ["otherwise"] = FieldNode(holder.Otherwise)
                });
                break;
            case ProtodefRegistryEntryHolderSet holderSet:
                AddNode(wrapper, JsonValue.Create("registryEntryHolderSet"));
                AddNode(wrapper, new JsonObject
                {
                    ["base"] = FieldNode(holderSet.Base),
                    ["otherwise"] = FieldNode(holderSet.Otherwise)
                });
                break;
            case ProtodefLoop loop:
                AddNode(wrapper, JsonValue.Create(loop.LoopName));
                AddNode(wrapper, new JsonObject
                {
                    ["endVal"] = JsonValue.Create(loop.EndValue),
                    ["type"] = ToNode(loop.Type)
                });
                break;
            default:
                throw new NotSupportedException(
                    $"Don't know how to serialize protodef type of runtime type {value.GetType().FullName}");
        }

        return wrapper;
    }

    private static JsonObject FieldNode(ProtodefContainerField field)
    {
        var node = new JsonObject();
        if (field.WireIndex is { } wireIndex)
            node["wireIndex"] = JsonValue.Create(wireIndex);
        if (field.Anon is { } anon)
            node["anon"] = JsonValue.Create(anon);
        if (field.Name is not null)
            node["name"] = JsonValue.Create(field.Name);
        node["type"] = ToNode(field.Type);
        return node;
    }

    private static JsonObject BitFieldNode(ProtodefBitFieldNode node) =>
        new()
        {
            ["name"] = JsonValue.Create(node.Name),
            ["size"] = JsonValue.Create(node.Size),
            ["signed"] = JsonValue.Create(node.Signed)
        };

    private static JsonObject BitFlagsNode(ProtodefBitFlags flags)
    {
        var node = new JsonObject
        {
            ["type"] = JsonValue.Create(flags.Type)
        };

        var values = new JsonArray();
        foreach (var flag in flags.Flags)
        {
            if (flag is string text)
                AddNode(values, JsonValue.Create(text));
            else
                throw new JsonException(
                    $"Flag must be a string, but got {flag?.GetType().Name ?? "null"}");
        }

        node["flags"] = values;
        if (flags.Big)
            node["big"] = JsonValue.Create(true);
        if (flags.Shift != 0)
            node["shift"] = JsonValue.Create(flags.Shift);
        return node;
    }

    private static JsonObject BufferNode(ProtodefBuffer buffer)
    {
        var node = new JsonObject();
        if (buffer.CountType is not null)
            node["countType"] = ToNode(buffer.CountType);
        if (buffer.Count is not null)
            node["count"] = CountNode(buffer.Count);
        if (buffer.Rest is { } rest)
            node["rest"] = JsonValue.Create(rest);
        return node;
    }

    private static JsonObject ArrayNode(ProtodefArray array)
    {
        var node = new JsonObject { ["type"] = ToNode(array.Type) };
        if (array.CountType is not null)
            node["countType"] = ToNode(array.CountType);
        if (array.Count is not null)
            node["count"] = CountNode(array.Count);
        return node;
    }

    private static JsonObject MapperNode(ProtodefMapper mapper)
    {
        var mappings = new JsonObject();
        foreach (var (key, value) in mapper.Mappings)
            mappings[key] = JsonValue.Create(value);
        return new JsonObject
        {
            ["type"] = ToNode(mapper.Type),
            ["mappings"] = mappings
        };
    }

    private static JsonObject SwitchNode(ProtodefSwitch sw)
    {
        var node = new JsonObject { ["compareTo"] = JsonValue.Create(sw.CompareTo) };
        if (sw.CompareToValue is not null)
            node["compareToValue"] = JsonValue.Create(sw.CompareToValue);
        if (sw.Fields is not null)
        {
            var fields = new JsonObject();
            foreach (var (key, value) in sw.Fields)
                fields[key] = ToNode(value);
            node["fields"] = fields;
        }

        if (sw.Default is not null)
            node["default"] = ToNode(sw.Default);

        return node;
    }

    private static JsonNode? CountNode(object count) =>
        count switch
        {
            int value => JsonValue.Create(value),
            string text => JsonValue.Create(text),
            _ => throw new JsonException($"Unsupported type {count.GetType()} for Count")
        };
}
