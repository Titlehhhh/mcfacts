using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Protodef.Converters;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

internal static class ProtodefJsonWriter
{
    public static string ToJson(ProtodefType type)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            ToNode(type)?.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void AddNode(JsonArray array, JsonNode? node) => array.Add(node);

    public static JsonNode? ToNode(ProtodefType? value)
    {
        if (value is null)
            return null;

        switch (value)
        {
            case ProtodefVarInt:
                return JsonValue.Create(ProtodefTypeNames.VarInt.Name);
            case ProtodefVarLong:
                return JsonValue.Create(ProtodefTypeNames.VarLong.Name);
            case ProtodefVoid:
                return JsonValue.Create(ProtodefTypeNames.Void.Name);
            case ProtodefString:
                return JsonValue.Create(ProtodefTypeNames.String.Name);
            case ProtodefBool:
                return JsonValue.Create(ProtodefTypeNames.Bool.Name);
            case ProtodefCustomType custom:
                return JsonValue.Create(custom.Name);
            case ProtodefNumericType numeric:
                return JsonValue.Create(numeric.ProtodefName);
        }

        var wrapper = new JsonArray();

        switch (value)
        {
            case ProtodefBitField bitField:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.BitField.Name));
                var bitFieldNodes = new JsonArray();
                foreach (var node in bitField)
                    AddNode(bitFieldNodes, BitFieldNode(node));
                AddNode(wrapper, bitFieldNodes);
                break;
            case ProtodefBitFlags bitFlags:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.BitFlags.Name));
                AddNode(wrapper, BitFlagsNode(bitFlags));
                break;
            case ProtodefBuffer buffer:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Buffer.Name));
                AddNode(wrapper, BufferNode(buffer));
                break;
            case ProtodefMapper mapper:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Mapper.Name));
                AddNode(wrapper, MapperNode(mapper));
                break;
            case ProtodefArray array:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Array.Name));
                AddNode(wrapper, ArrayNode(array));
                break;
            case ProtodefPrefixedString prefixed:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.PrefixedString.Name));
                if (prefixed.CountType is null)
                    throw new JsonException("A pstring requires a non-null 'countType'.");
                AddNode(wrapper, new JsonObject { [ProtodefJsonKeys.CountType] = ToNode(prefixed.CountType) });
                break;
            case ProtodefCustomSwitch customSwitch:
                AddNode(wrapper, JsonValue.Create(customSwitch.Owner));
                AddNode(wrapper, SwitchNode(customSwitch));
                break;
            case ProtodefSwitch sw:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Switch.Name));
                AddNode(wrapper, SwitchNode(sw));
                break;
            case ProtodefTopBitSetTerminatedArray topBitSet:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.TopBitSetTerminatedArray.Name));
                AddNode(wrapper, new JsonObject { [ProtodefJsonKeys.Type] = ToNode(topBitSet.Type) });
                break;
            case ProtodefOption option:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Option.Name));
                AddNode(wrapper, ToNode(option.Type));
                break;
            case ProtodefContainer container:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.Container.Name));
                var fields = new JsonArray();
                foreach (var field in container.Fields)
                    AddNode(fields, FieldNode(field));
                AddNode(wrapper, fields);
                break;
            case ProtodefRegistryEntryHolder holder:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.RegistryEntryHolder.Name));
                AddNode(wrapper, new JsonObject
                {
                    [ProtodefJsonKeys.BaseName] = JsonValue.Create(holder.BaseName),
                    [ProtodefJsonKeys.Otherwise] = FieldNode(holder.Otherwise)
                });
                break;
            case ProtodefRegistryEntryHolderSet holderSet:
                AddNode(wrapper, JsonValue.Create(ProtodefTypeNames.RegistryEntryHolderSet.Name));
                AddNode(wrapper, new JsonObject
                {
                    [ProtodefJsonKeys.Base] = FieldNode(holderSet.Base),
                    [ProtodefJsonKeys.Otherwise] = FieldNode(holderSet.Otherwise)
                });
                break;
            case ProtodefLoop loop:
                AddNode(wrapper, JsonValue.Create(loop.LoopName));
                AddNode(wrapper, new JsonObject
                {
                    [ProtodefJsonKeys.EndVal] = JsonValue.Create(loop.EndValue),
                    [ProtodefJsonKeys.Type] = ToNode(loop.Type)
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
            node[ProtodefJsonKeys.WireIndex] = JsonValue.Create(wireIndex);
        if (field.Anon is { } anon)
            node[ProtodefJsonKeys.Anon] = JsonValue.Create(anon);
        if (field.Name is not null)
            node[ProtodefJsonKeys.Name] = JsonValue.Create(field.Name);
        node[ProtodefJsonKeys.Type] = ToNode(field.Type);
        return node;
    }

    private static JsonObject BitFieldNode(ProtodefBitFieldNode node) =>
        new()
        {
            [ProtodefJsonKeys.Name] = JsonValue.Create(node.Name),
            [ProtodefJsonKeys.Size] = JsonValue.Create(node.Size),
            [ProtodefJsonKeys.Signed] = JsonValue.Create(node.Signed)
        };

    private static JsonObject BitFlagsNode(ProtodefBitFlags flags)
    {
        var node = new JsonObject
        {
            [ProtodefJsonKeys.Type] = JsonValue.Create(flags.Type)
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

        node[ProtodefJsonKeys.Flags] = values;
        if (flags.Big)
            node[ProtodefJsonKeys.Big] = JsonValue.Create(true);
        if (flags.Shift != 0)
            node[ProtodefJsonKeys.Shift] = JsonValue.Create(flags.Shift);
        return node;
    }

    private static JsonObject BufferNode(ProtodefBuffer buffer)
    {
        var node = new JsonObject();
        if (buffer.CountType is not null)
            node[ProtodefJsonKeys.CountType] = ToNode(buffer.CountType);
        if (buffer.Count is not null)
            node[ProtodefJsonKeys.Count] = CountNode(buffer.Count);
        if (buffer.Rest is { } rest)
            node[ProtodefJsonKeys.Rest] = JsonValue.Create(rest);
        return node;
    }

    private static JsonObject ArrayNode(ProtodefArray array)
    {
        var node = new JsonObject { [ProtodefJsonKeys.Type] = ToNode(array.Type) };
        if (array.CountType is not null)
            node[ProtodefJsonKeys.CountType] = ToNode(array.CountType);
        if (array.Count is not null)
            node[ProtodefJsonKeys.Count] = CountNode(array.Count);
        return node;
    }

    private static JsonObject MapperNode(ProtodefMapper mapper)
    {
        var mappings = new JsonObject();
        foreach (var (key, value) in mapper.Mappings)
            mappings[key] = JsonValue.Create(value);
        return new JsonObject
        {
            [ProtodefJsonKeys.Type] = ToNode(mapper.Type),
            [ProtodefJsonKeys.Mappings] = mappings
        };
    }

    private static JsonObject SwitchNode(ProtodefSwitch sw)
    {
        var node = new JsonObject { [ProtodefJsonKeys.CompareTo] = JsonValue.Create(sw.CompareTo) };
        if (sw.CompareToValue is not null)
            node[ProtodefJsonKeys.CompareToValue] = JsonValue.Create(sw.CompareToValue);
        if (sw.Fields is not null)
        {
            var fields = new JsonObject();
            foreach (var (key, value) in sw.Fields)
                fields[key] = ToNode(value);
            node[ProtodefJsonKeys.Fields] = fields;
        }

        if (sw.Default is not null)
            node[ProtodefJsonKeys.Default] = ToNode(sw.Default);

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
