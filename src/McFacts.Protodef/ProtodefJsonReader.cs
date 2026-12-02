using System;
using System.Collections.Generic;
using System.Text.Json;
using Protodef.Converters;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

/// <summary>
/// Reads the ProtoDef type tree out of <c>protocol.json</c> with plain <see cref="JsonDocument"/>
/// access. No <c>JsonSerializer.Deserialize</c>, no converters that build metadata at run time:
/// dispatch is a <c>switch</c> over the known ProtoDef type names.
/// </summary>
/// <remarks>
/// The shape produced here is the same one the old reflection converter produced, including the
/// <see cref="ProtodefType.OnDeserialized"/> call on every node that is built from an array form.
/// Keep the two in step if a new ProtoDef type is modelled.
/// </remarks>
internal static class ProtodefJsonReader
{
    public static ProtodefType ReadType(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return ReadNamed(element.GetString()!);
            case JsonValueKind.Array:
                return ReadForm(element);
            default:
                throw new JsonException($"Expected a ProtoDef type but found {element.ValueKind}.");
        }
    }

    private static ProtodefType ReadForm(JsonElement array)
    {
        using var items = array.EnumerateArray();
        if (!items.MoveNext())
            throw new JsonException("A ProtoDef type array must contain a type name.");

        var name = items.Current.ValueKind == JsonValueKind.String
            ? items.Current.GetString()!
            : throw new JsonException("A ProtoDef type array must start with a type name string.");

        if (!items.MoveNext())
            throw new JsonException($"ProtoDef type '{name}' has no payload.");

        var payload = items.Current;

        var result = name switch
        {
            ProtodefNames.Container => new ProtodefContainer(ReadContainerFields(payload)),
            ProtodefNames.BitField => new ProtodefBitField(ReadBitFieldNodes(payload)),
            "bitflags" => ReadBitFlags(payload),
            ProtodefNames.Buffer => ReadBuffer(payload),
            ProtodefNames.Mapper => ReadMapper(payload),
            ProtodefNames.Array => ReadArray(payload),
            ProtodefNames.Option => new ProtodefOption(ReadType(payload)),
            "pstring" => new ProtodefPrefixedString(ReadRequiredType(payload, "countType")),
            ProtodefNames.Switch => ReadSwitch(payload),
            "topBitSetTerminatedArray" => ReadTopBitSetTerminatedArray(payload),
            "registryEntryHolder" => ReadRegistryEntryHolder(payload),
            "registryEntryHolderSet" => ReadRegistryEntryHolderSet(payload),
            _ => ReadUnknown(name, payload)
        };

        result.OnDeserialized();
        return result;
    }

    private static ProtodefType ReadNamed(string name)
    {
        var number = ReadNumber(name);
        if (number is not null)
            return number;

        return name switch
        {
            "varint" => new ProtodefVarInt(),
            "varlong" => new ProtodefVarLong(),
            "void" => new ProtodefVoid(),
            "string" => new ProtodefString(),
            "bool" => new ProtodefBool(),
            _ => new ProtodefCustomType(name)
        };
    }

    private static List<ProtodefContainerField> ReadContainerFields(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException("A container payload must be an array of fields.");

        var fields = new List<ProtodefContainerField>();
        foreach (var element in payload.EnumerateArray())
            fields.Add(ReadContainerField(element));

        return fields;
    }

    private static ProtodefContainerField ReadContainerField(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException("A container field must be an object.");

        bool? anon = null;
        string? name = null;
        ProtodefType? type = null;

        foreach (var property in element.EnumerateObject())
        {
            switch (property.Name)
            {
                case "anon":
                    anon = property.Value.GetBoolean();
                    break;
                case "name":
                    name = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.GetString();
                    break;
                case "type":
                    type = ReadType(property.Value);
                    break;
                // "wireIndex" is derived from field order (ProtodefContainer.ReindexFields), not read.
            }
        }

        if (type is null)
            throw new JsonException("A container field has no 'type'.");

        return new ProtodefContainerField(anon, name, type);
    }

    private static List<ProtodefBitFieldNode> ReadBitFieldNodes(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException("A bitfield payload must be an array of nodes.");

        var nodes = new List<ProtodefBitFieldNode>();
        foreach (var element in payload.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
                throw new JsonException("A bitfield node must be an object.");

            var node = new ProtodefBitFieldNode();
            foreach (var property in element.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "name":
                        node.Name = property.Value.GetString()!;
                        break;
                    case "size":
                        node.Size = property.Value.GetInt32();
                        break;
                    case "signed":
                        node.Signed = property.Value.GetBoolean();
                        break;
                }
            }

            nodes.Add(node);
        }

        return nodes;
    }

    private static ProtodefBitFlags ReadBitFlags(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A bitflags payload must be an object.");

        string? type = null;
        object[]? flags = null;
        var big = false;
        var shift = 0;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "type":
                    type = property.Value.GetString();
                    break;
                case "flags":
                    if (property.Value.ValueKind != JsonValueKind.Array)
                        throw new JsonException("Bitflags 'flags' must be an array.");
                    var list = new List<object>();
                    foreach (var flag in property.Value.EnumerateArray())
                    {
                        if (flag.ValueKind != JsonValueKind.String)
                            throw new JsonException("A bitflags flag must be a string.");
                        list.Add(flag.GetString()!);
                    }

                    flags = list.ToArray();
                    break;
                case "big":
                    big = property.Value.GetBoolean();
                    break;
                case "shift":
                    shift = property.Value.GetInt32();
                    break;
            }
        }

        if (type is null)
            throw new JsonException("Missing required 'type' in bitflags.");
        if (flags is null)
            throw new JsonException("Missing required 'flags' in bitflags.");

        return new ProtodefBitFlags(type, flags, big, shift);
    }

    private static ProtodefBuffer ReadBuffer(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A buffer payload must be an object.");

        var buffer = new ProtodefBuffer();
        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "countType":
                    buffer.CountType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value);
                    break;
                case "count":
                    buffer.Count = ReadCount(property.Value);
                    break;
                case "rest":
                    buffer.Rest = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : property.Value.GetBoolean();
                    break;
            }
        }

        return buffer;
    }

    private static ProtodefArray ReadArray(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("An array payload must be an object.");

        ProtodefType? type = null;
        ProtodefType? countType = null;
        object? count = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "type":
                    type = ReadType(property.Value);
                    break;
                case "countType":
                    countType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value);
                    break;
                case "count":
                    count = ReadCount(property.Value);
                    break;
            }
        }

        if (type is null)
            throw new JsonException("An array has no 'type'.");

        return new ProtodefArray { Type = type, CountType = countType, Count = count };
    }

    private static ProtodefMapper ReadMapper(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A mapper payload must be an object.");

        ProtodefType? type = null;
        var mappings = new Dictionary<string, string>();

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "type":
                    type = ReadType(property.Value);
                    break;
                case "mappings":
                    if (property.Value.ValueKind != JsonValueKind.Object)
                        throw new JsonException("Mapper 'mappings' must be an object.");
                    foreach (var mapping in property.Value.EnumerateObject())
                        mappings[mapping.Name] = mapping.Value.GetString()!;
                    break;
            }
        }

        if (type is null)
            throw new JsonException("A mapper has no 'type'.");

        return new ProtodefMapper(type, mappings);
    }

    private static ProtodefSwitch ReadSwitch(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A switch payload must be an object.");

        string? compareTo = null;
        string? compareToValue = null;
        Dictionary<string, ProtodefType>? fields = null;
        ProtodefType? @default = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "compareTo":
                    compareTo = property.Value.GetString();
                    break;
                case "compareToValue":
                    compareToValue = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : property.Value.GetString();
                    break;
                case "fields":
                    if (property.Value.ValueKind != JsonValueKind.Object)
                        throw new JsonException("Switch 'fields' must be an object.");
                    fields = new Dictionary<string, ProtodefType>();
                    foreach (var field in property.Value.EnumerateObject())
                        fields[field.Name] = ReadType(field.Value);
                    break;
                case "default":
                    @default = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value);
                    break;
            }
        }

        return new ProtodefSwitch
        {
            CompareTo = compareTo!,
            CompareToValue = compareToValue,
            Fields = fields,
            Default = @default
        };
    }

    private static ProtodefTopBitSetTerminatedArray ReadTopBitSetTerminatedArray(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A topBitSetTerminatedArray payload must be an object.");

        return new ProtodefTopBitSetTerminatedArray
        {
            Type = ReadRequiredType(payload, "type")
        };
    }

    private static ProtodefRegistryEntryHolder ReadRegistryEntryHolder(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A registryEntryHolder payload must be an object.");

        string? baseName = null;
        ProtodefContainerField? otherwise = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "baseName":
                    baseName = property.Value.GetString();
                    break;
                case "otherwise":
                    otherwise = ReadContainerField(property.Value);
                    break;
            }
        }

        if (otherwise is null)
            throw new JsonException("A registryEntryHolder has no 'otherwise'.");

        return new ProtodefRegistryEntryHolder { BaseName = baseName!, Otherwise = otherwise };
    }

    private static ProtodefRegistryEntryHolderSet ReadRegistryEntryHolderSet(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException("A registryEntryHolderSet payload must be an object.");

        ProtodefContainerField? @base = null;
        ProtodefContainerField? otherwise = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "base":
                    @base = ReadContainerField(property.Value);
                    break;
                case "otherwise":
                    otherwise = ReadContainerField(property.Value);
                    break;
            }
        }

        if (@base is null || otherwise is null)
            throw new JsonException("A registryEntryHolderSet needs 'base' and 'otherwise'.");

        return new ProtodefRegistryEntryHolderSet { Base = @base, Otherwise = otherwise };
    }

    private static ProtodefType ReadUnknown(string name, JsonElement payload)
    {
        if (payload.ValueKind == JsonValueKind.Object)
        {
            var propertyCount = 0;
            JsonElement compareTo = default;
            var hasCompareTo = false;

            foreach (var property in payload.EnumerateObject())
            {
                propertyCount++;
                if (property.NameEquals("compareTo"))
                {
                    compareTo = property.Value;
                    hasCompareTo = true;
                }
            }

            // A single-property object that names a compareTo path is the custom switch form.
            if (propertyCount == 1)
            {
                if (!hasCompareTo)
                    throw new JsonException($"Unknown type '{name}' in a single-property object.");
                return new ProtodefCustomSwitch
                {
                    Owner = name,
                    CompareTo = compareTo.GetString()!
                };
            }

            // Otherwise the unknown type is a ProtoDef loop: { endVal, type }.
            uint endValue = 0;
            ProtodefType? loopType = null;
            foreach (var property in payload.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "endVal":
                        endValue = property.Value.GetUInt32();
                        break;
                    case "type":
                        loopType = ReadType(property.Value);
                        break;
                }
            }

            if (loopType is null)
                throw new JsonException($"Unknown type '{name}' is not a loop.");

            return new ProtodefLoop { LoopName = name, EndValue = endValue, Type = loopType };
        }

        throw new JsonException($"Unknown type '{name}'.");
    }

    private static object? ReadCount(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Number => element.GetInt32(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null => null,
            _ => throw new JsonException($"Unsupported count token {element.ValueKind}.")
        };

    private static ProtodefType ReadRequiredType(JsonElement payload, string propertyName)
    {
        if (payload.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in payload.EnumerateObject())
            {
                if (property.Name == propertyName)
                    return ReadType(property.Value);
            }
        }

        throw new JsonException($"Missing required '{propertyName}'.");
    }

    private static ProtodefNumericType? ReadNumber(string name)
    {
        return name switch
        {
            "i8" => new ProtodefNumericType("sbyte", "i8", true, ByteOrder.BigEndian),
            "u8" => new ProtodefNumericType("byte", "u8", false, ByteOrder.BigEndian),
            "i16" => new ProtodefNumericType("short", "i16", true, ByteOrder.BigEndian),
            "u16" => new ProtodefNumericType("ushort", "u16", false, ByteOrder.BigEndian),
            "li16" => new ProtodefNumericType("short", "li16", true, ByteOrder.LittleEndian),
            "lu16" => new ProtodefNumericType("ushort", "lu16", false, ByteOrder.LittleEndian),
            "i32" => new ProtodefNumericType("int", "i32", true, ByteOrder.BigEndian),
            "u32" => new ProtodefNumericType("unit", "u32", false, ByteOrder.BigEndian),
            "li32" => new ProtodefNumericType("int", "li32", true, ByteOrder.LittleEndian),
            "lu32" => new ProtodefNumericType("uint", "lu32", false, ByteOrder.LittleEndian),
            "i64" => new ProtodefNumericType("long", "i64", true, ByteOrder.BigEndian),
            "u64" => new ProtodefNumericType("ulong", "u64", false, ByteOrder.BigEndian),
            "li64" => new ProtodefNumericType("long", "li64", true, ByteOrder.LittleEndian),
            "lu64" => new ProtodefNumericType("ulong", "lu64", false, ByteOrder.LittleEndian),
            "f32" => new ProtodefNumericType("float", "f32", true, ByteOrder.BigEndian),
            "lf32" => new ProtodefNumericType("float", "lf32", true, ByteOrder.LittleEndian),
            "f64" => new ProtodefNumericType("double", "f64", true, ByteOrder.BigEndian),
            "lf64" => new ProtodefNumericType("double", "lf64", true, ByteOrder.LittleEndian),
            _ => null
        };
    }
}
