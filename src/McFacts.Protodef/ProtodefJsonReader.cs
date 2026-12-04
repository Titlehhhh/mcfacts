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
/// dispatch is a <c>switch</c> over the forms declared in <see cref="ProtodefTypeNames"/>.
/// </summary>
/// <remarks>
/// The shape produced here is the same one the old reflection converter produced, including the
/// <see cref="ProtodefType.OnDeserialized"/> call on every node that is built from an array form.
/// An unknown type name is an error: guessing a construct from the payload shape turns a new
/// ProtoDef feature into a plausible but wrong node that only surfaces much later.
/// </remarks>
internal static class ProtodefJsonReader
{
    public static ProtodefType ReadType(JsonElement element, string? source = null)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return ReadNamed(element.GetString()!);
            case JsonValueKind.Array:
                return ReadForm(element, source);
            default:
                throw new JsonException(
                    $"Expected a ProtoDef type but found {element.ValueKind} in '{Describe(source)}'.");
        }
    }

    private static ProtodefType ReadForm(JsonElement array, string? source)
    {
        using var items = array.EnumerateArray();
        if (!items.MoveNext())
            throw new JsonException($"A ProtoDef type array must contain a type name in '{Describe(source)}'.");

        var name = items.Current.ValueKind == JsonValueKind.String
            ? items.Current.GetString()!
            : throw new JsonException(
                $"A ProtoDef type array must start with a type name string in '{Describe(source)}'.");

        if (!items.MoveNext())
            throw new JsonException($"ProtoDef type '{name}' has no payload in '{Describe(source)}'.");

        var payload = items.Current;

        if (!ProtodefTypeNames.TryGet(name, out var info))
            throw UnknownType(name, source);

        var result = info.Form switch
        {
            ProtodefForm.Container => (ProtodefType)new ProtodefContainer(ReadContainerFields(payload, source)),
            ProtodefForm.BitField => new ProtodefBitField(ReadBitFieldNodes(payload)),
            ProtodefForm.BitFlags => ReadBitFlags(payload),
            ProtodefForm.Buffer => ReadBuffer(payload, source),
            ProtodefForm.Mapper => ReadMapper(payload, source),
            ProtodefForm.Array => ReadArray(payload, source),
            ProtodefForm.Option => new ProtodefOption(ReadType(payload, source)),
            ProtodefForm.PrefixedString => new ProtodefPrefixedString(ReadRequiredType(payload, "countType", source)),
            ProtodefForm.Switch => ReadSwitch(payload, source),
            ProtodefForm.TopBitSetTerminatedArray => ReadTopBitSetTerminatedArray(payload, source),
            ProtodefForm.RegistryEntryHolder => ReadRegistryEntryHolder(payload, source),
            ProtodefForm.RegistryEntryHolderSet => ReadRegistryEntryHolderSet(payload, source),
            ProtodefForm.Loop => ReadLoop(name, payload, source),
            ProtodefForm.CustomSwitch => ReadCustomSwitch(name, payload, source),
            _ => throw UnknownType(name, source)
        };

        result.OnDeserialized();
        return result;
    }

    private static ProtodefType ReadNamed(string name)
    {
        if (!ProtodefTypeNames.TryGet(name, out var info))
            return new ProtodefCustomType(name);

        return info.Form switch
        {
            ProtodefForm.Number => info.CreateNumber(),
            ProtodefForm.Primitive => info.Create!(),
            _ => new ProtodefCustomType(name)
        };
    }

    private static List<ProtodefContainerField> ReadContainerFields(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException($"A container payload must be an array of fields in '{Describe(source)}'.");

        var fields = new List<ProtodefContainerField>();
        foreach (var element in payload.EnumerateArray())
            fields.Add(ReadContainerField(element, source));

        return fields;
    }

    private static ProtodefContainerField ReadContainerField(JsonElement element, string? source)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A container field must be an object in '{Describe(source)}'.");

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
                    type = ReadType(property.Value, source);
                    break;
                // "wireIndex" is derived from field order (ProtodefContainer.ReindexFields), not read.
            }
        }

        if (type is null)
            throw new JsonException($"A container field has no 'type' in '{Describe(source)}'.");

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

    private static ProtodefBuffer ReadBuffer(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A buffer payload must be an object in '{Describe(source)}'.");

        var buffer = new ProtodefBuffer();
        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "countType":
                    buffer.CountType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source);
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

    private static ProtodefArray ReadArray(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"An array payload must be an object in '{Describe(source)}'.");

        ProtodefType? type = null;
        ProtodefType? countType = null;
        object? count = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "type":
                    type = ReadType(property.Value, source);
                    break;
                case "countType":
                    countType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source);
                    break;
                case "count":
                    count = ReadCount(property.Value);
                    break;
            }
        }

        if (type is null)
            throw new JsonException($"An array has no 'type' in '{Describe(source)}'.");

        return new ProtodefArray { Type = type, CountType = countType, Count = count };
    }

    private static ProtodefMapper ReadMapper(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A mapper payload must be an object in '{Describe(source)}'.");

        ProtodefType? type = null;
        var mappings = new Dictionary<string, string>();

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "type":
                    type = ReadType(property.Value, source);
                    break;
                case "mappings":
                    if (property.Value.ValueKind != JsonValueKind.Object)
                        throw new JsonException($"Mapper 'mappings' must be an object in '{Describe(source)}'.");
                    foreach (var mapping in property.Value.EnumerateObject())
                        mappings[mapping.Name] = mapping.Value.GetString()!;
                    break;
            }
        }

        if (type is null)
            throw new JsonException($"A mapper has no 'type' in '{Describe(source)}'.");

        return new ProtodefMapper(type, mappings);
    }

    private static ProtodefSwitch ReadSwitch(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A switch payload must be an object in '{Describe(source)}'.");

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
                        throw new JsonException($"Switch 'fields' must be an object in '{Describe(source)}'.");
                    fields = new Dictionary<string, ProtodefType>();
                    foreach (var field in property.Value.EnumerateObject())
                        fields[field.Name] = ReadType(field.Value, source);
                    break;
                case "default":
                    @default = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source);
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

    private static ProtodefTopBitSetTerminatedArray ReadTopBitSetTerminatedArray(
        JsonElement payload,
        string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"A topBitSetTerminatedArray payload must be an object in '{Describe(source)}'.");

        return new ProtodefTopBitSetTerminatedArray
        {
            Type = ReadRequiredType(payload, "type", source)
        };
    }

    private static ProtodefRegistryEntryHolder ReadRegistryEntryHolder(JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A registryEntryHolder payload must be an object in '{Describe(source)}'.");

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
                    otherwise = ReadContainerField(property.Value, source);
                    break;
            }
        }

        if (otherwise is null)
            throw new JsonException($"A registryEntryHolder has no 'otherwise' in '{Describe(source)}'.");

        return new ProtodefRegistryEntryHolder { BaseName = baseName!, Otherwise = otherwise };
    }

    private static ProtodefRegistryEntryHolderSet ReadRegistryEntryHolderSet(
        JsonElement payload,
        string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"A registryEntryHolderSet payload must be an object in '{Describe(source)}'.");

        ProtodefContainerField? @base = null;
        ProtodefContainerField? otherwise = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "base":
                    @base = ReadContainerField(property.Value, source);
                    break;
                case "otherwise":
                    otherwise = ReadContainerField(property.Value, source);
                    break;
            }
        }

        if (@base is null || otherwise is null)
            throw new JsonException(
                $"A registryEntryHolderSet needs 'base' and 'otherwise' in '{Describe(source)}'.");

        return new ProtodefRegistryEntryHolderSet { Base = @base, Otherwise = otherwise };
    }

    /// <summary>Reads <c>[loopName, {"endVal": …, "type": …}]</c>.</summary>
    private static ProtodefLoop ReadLoop(string name, JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A loop payload must be an object in '{Describe(source)}'.");

        uint? endValue = null;
        ProtodefType? loopType = null;

        foreach (var property in payload.EnumerateObject())
        {
            switch (property.Name)
            {
                case "endVal":
                    endValue = property.Value.GetUInt32();
                    break;
                case "type":
                    loopType = ReadType(property.Value, source);
                    break;
            }
        }

        if (endValue is null)
            throw new JsonException($"Loop type '{name}' has no 'endVal' in '{Describe(source)}'.");
        if (loopType is null)
            throw new JsonException($"Loop type '{name}' has no 'type' in '{Describe(source)}'.");

        return new ProtodefLoop { LoopName = name, EndValue = endValue.Value, Type = loopType };
    }

    /// <summary>Reads <c>[typeName, {"compareTo": …}]</c>, the parameterized switch instance.</summary>
    private static ProtodefCustomSwitch ReadCustomSwitch(string name, JsonElement payload, string? source)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A '{name}' payload must be an object in '{Describe(source)}'.");

        string? compareTo = null;
        var propertyCount = 0;
        foreach (var property in payload.EnumerateObject())
        {
            propertyCount++;
            if (property.Name == "compareTo")
                compareTo = property.Value.GetString();
        }

        if (propertyCount != 1 || compareTo is null)
            throw new JsonException(
                $"'{name}' must be an object with a single 'compareTo' string in '{Describe(source)}'.");

        return new ProtodefCustomSwitch { Owner = name, CompareTo = compareTo };
    }

    private static JsonException UnknownType(string name, string? source) =>
        new($"Unknown ProtoDef type '{name}' in '{Describe(source)}'. Add it to ProtodefJsonReader if it is a real construct.");

    private static string Describe(string? source) => source ?? "<inline>";

    private static object? ReadCount(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Number => element.GetInt32(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null => null,
            _ => throw new JsonException($"Unsupported count token {element.ValueKind}.")
        };

    private static ProtodefType ReadRequiredType(JsonElement payload, string propertyName, string? source)
    {
        if (payload.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in payload.EnumerateObject())
            {
                if (property.Name == propertyName)
                    return ReadType(property.Value, source);
            }
        }

        throw new JsonException($"Missing required '{propertyName}' in '{Describe(source)}'.");
    }
}
