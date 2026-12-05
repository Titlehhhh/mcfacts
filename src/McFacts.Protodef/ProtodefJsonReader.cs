using System;
using System.Collections.Generic;
using System.Text.Json;
using Protodef.Converters;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace Protodef;

internal static class ProtodefJsonReader
{
    public static ProtodefType ReadType(JsonElement element, string? source = null, string? path = null)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return ReadNamed(element.GetString()!, source, path);
            case JsonValueKind.Array:
                return ReadForm(element, source, path);
            default:
                throw new JsonException(
                    $"Expected a ProtoDef type but found {element.ValueKind} in '{Describe(source, path)}'.");
        }
    }

    private static ProtodefType ReadForm(JsonElement array, string? source, string? path)
    {
        using var items = array.EnumerateArray();
        if (!items.MoveNext())
            throw new JsonException(
                $"A ProtoDef type array must contain a type name in '{Describe(source, path)}'.");

        var name = items.Current.ValueKind == JsonValueKind.String
            ? items.Current.GetString()!
            : throw new JsonException(
                $"A ProtoDef type array must start with a type name string in '{Describe(source, path)}'.");

        if (!items.MoveNext())
            throw new JsonException(
                $"ProtoDef type '{name}' has no payload in '{Describe(source, path)}'.");

        var payload = items.Current;

        if (items.MoveNext())
            throw new JsonException(
                $"ProtoDef type '{name}' has too many elements in '{Describe(source, path)}'.");

        if (!ProtodefTypeNames.TryGet(name, out var info))
            throw UnknownType(name, source, path);

        ProtodefType? result = null;
        switch (info.Form)
        {
            case ProtodefForm.Container:
                result = new ProtodefContainer(ReadContainerFields(payload, source, path));
                break;
            case ProtodefForm.BitField:
                result = new ProtodefBitField(ReadBitFieldNodes(payload, source, path));
                break;
            case ProtodefForm.BitFlags:
                result = ReadBitFlags(payload, source, path);
                break;
            case ProtodefForm.Buffer:
                result = ReadBuffer(payload, source, path);
                break;
            case ProtodefForm.Mapper:
                result = ReadMapper(payload, source, path);
                break;
            case ProtodefForm.Array:
                result = ReadArray(payload, source, path);
                break;
            case ProtodefForm.Option:
                result = new ProtodefOption(ReadType(payload, source, path));
                break;
            case ProtodefForm.PrefixedString:
                result = new ProtodefPrefixedString(
                    ReadRequiredType(payload, ProtodefJsonKeys.CountType, "pstring", source, path));
                break;
            case ProtodefForm.Switch:
                result = ReadSwitch(payload, source, path);
                break;
            case ProtodefForm.TopBitSetTerminatedArray:
                result = ReadTopBitSetTerminatedArray(payload, source, path);
                break;
            case ProtodefForm.RegistryEntryHolder:
                result = ReadRegistryEntryHolder(payload, source, path);
                break;
            case ProtodefForm.RegistryEntryHolderSet:
                result = ReadRegistryEntryHolderSet(payload, source, path);
                break;
            case ProtodefForm.Loop:
                result = ReadLoop(name, payload, source, path);
                break;
            case ProtodefForm.CustomSwitch:
                result = ReadCustomSwitch(name, payload, source, path);
                break;
            case ProtodefForm.Primitive:
            case ProtodefForm.Number:
                throw new JsonException(
                    $"Type '{name}' is not a parameterized construct in '{Describe(source, path)}'.");
        }

        if (result is null)
            throw new JsonException(
                $"Unsupported ProtoDef form '{info.Form}' for type '{name}' in '{Describe(source, path)}'.");

        result.OnDeserialized();
        return result;
    }

    private static ProtodefType ReadNamed(string name, string? source, string? path)
    {
        if (!ProtodefTypeNames.TryGet(name, out var info))
            return new ProtodefCustomType(name);

        return info.Form switch
        {
            ProtodefForm.Number => info.CreateNumber(),
            ProtodefForm.Primitive => info.Create!(),
            _ => throw new JsonException(
                $"Construct '{name}' requires a payload, but a string was given in '{Describe(source, path)}'.")
        };
    }

    private static List<ProtodefContainerField> ReadContainerFields(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException(
                $"A container payload must be an array of fields in '{Describe(source, path)}'.");

        var fields = new List<ProtodefContainerField>();
        var index = 0;
        foreach (var element in payload.EnumerateArray())
        {
            fields.Add(ReadContainerField(element, source, Index(Member(path, ProtodefJsonKeys.Fields), index), index));
            index++;
        }

        return fields;
    }

    private static ProtodefContainerField ReadContainerField(
        JsonElement element,
        string? source,
        string? path,
        int? position = null)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A container field must be an object in '{Describe(source, path)}'.");

        bool? anon = null;
        string? name = null;
        ProtodefType? type = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in element.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a container field", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.WireIndex:
                    var wireIndex = property.Value.GetInt32();
                    if (position is { } expected && wireIndex != expected)
                        throw new JsonException(
                            $"Container field 'wireIndex' is {wireIndex} but appears at position {expected} in '{Describe(source, path)}'.");
                    break;
                case ProtodefJsonKeys.Anon:
                    anon = property.Value.GetBoolean();
                    break;
                case ProtodefJsonKeys.Name:
                    name = property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.GetString();
                    break;
                case ProtodefJsonKeys.Type:
                    type = ReadType(property.Value, source, Member(path, ProtodefJsonKeys.Type));
                    break;
                default:
                    throw UnknownKey(property.Name, "a container field", source, path);
            }
        }

        if (type is null)
            throw new JsonException($"A container field has no 'type' in '{Describe(source, path)}'.");

        return new ProtodefContainerField(anon, name, type);
    }

    private static List<ProtodefBitFieldNode> ReadBitFieldNodes(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException($"A bitfield payload must be an array of nodes in '{Describe(source, path)}'.");

        var nodes = new List<ProtodefBitFieldNode>();
        var index = 0;
        foreach (var element in payload.EnumerateArray())
        {
            nodes.Add(ReadBitFieldNode(element, source, Index(path, index)));
            index++;
        }

        return nodes;
    }

    private static ProtodefBitFieldNode ReadBitFieldNode(
        JsonElement element,
        string? source,
        string? nodePath)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A bitfield node must be an object in '{Describe(source, nodePath)}'.");

        var node = new ProtodefBitFieldNode();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasName = false;
        var hasSize = false;

        foreach (var property in element.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a bitfield node", source, nodePath);
            switch (property.Name)
            {
                case ProtodefJsonKeys.Name:
                    node.Name = property.Value.GetString()!;
                    hasName = true;
                    break;
                case ProtodefJsonKeys.Size:
                    node.Size = property.Value.GetInt32();
                    hasSize = true;
                    break;
                case ProtodefJsonKeys.Signed:
                    node.Signed = property.Value.GetBoolean();
                    break;
                default:
                    throw UnknownKey(property.Name, "a bitfield node", source, nodePath);
            }
        }

        if (!hasName)
            throw new JsonException(
                $"A bitfield node has no required 'name' in '{Describe(source, nodePath)}'.");
        if (!hasSize)
            throw new JsonException(
                $"A bitfield node has no required 'size' in '{Describe(source, nodePath)}'.");

        return node;
    }

    private static ProtodefBitFlags ReadBitFlags(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A bitflags payload must be an object in '{Describe(source, path)}'.");

        string? type = null;
        object[]? flags = null;
        var big = false;
        var shift = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "bitflags", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.Type:
                    type = property.Value.GetString();
                    break;
                case ProtodefJsonKeys.Flags:
                    flags = ReadFlags(property.Value, source, path);
                    break;
                case ProtodefJsonKeys.Big:
                    big = property.Value.GetBoolean();
                    break;
                case ProtodefJsonKeys.Shift:
                    shift = property.Value.GetInt32();
                    break;
                default:
                    throw UnknownKey(property.Name, "bitflags", source, path);
            }
        }

        if (type is null)
            throw new JsonException($"Bitflags has no required 'type' in '{Describe(source, path)}'.");
        if (flags is null)
            throw new JsonException($"Bitflags has no required 'flags' in '{Describe(source, path)}'.");

        return new ProtodefBitFlags(type, flags, big, shift);
    }

    private static object[] ReadFlags(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Array)
            throw new JsonException($"Bitflags 'flags' must be an array in '{Describe(source, path)}'.");

        var list = new List<object>();
        foreach (var flag in payload.EnumerateArray())
        {
            if (flag.ValueKind != JsonValueKind.String)
                throw new JsonException(
                    $"A bitflags flag must be a string in '{Describe(source, path)}'.");
            list.Add(flag.GetString()!);
        }

        return list.ToArray();
    }

    private static ProtodefBuffer ReadBuffer(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A buffer payload must be an object in '{Describe(source, path)}'.");

        var buffer = new ProtodefBuffer();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a buffer", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.CountType:
                    buffer.CountType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source, Member(path, ProtodefJsonKeys.CountType));
                    break;
                case ProtodefJsonKeys.Count:
                    buffer.Count = ReadCount(property.Value, source, Member(path, ProtodefJsonKeys.Count));
                    break;
                case ProtodefJsonKeys.Rest:
                    buffer.Rest = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : property.Value.GetBoolean();
                    break;
                default:
                    throw UnknownKey(property.Name, "a buffer", source, path);
            }
        }

        if (buffer.CountType is null && buffer.Count is null && buffer.Rest is null)
            throw new JsonException(
                $"A buffer must specify at least one of 'countType', 'count' or 'rest' in '{Describe(source, path)}'.");

        return buffer;
    }

    private static ProtodefArray ReadArray(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"An array payload must be an object in '{Describe(source, path)}'.");

        ProtodefType? type = null;
        ProtodefType? countType = null;
        object? count = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "an array", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.Type:
                    type = ReadType(property.Value, source, Member(path, ProtodefJsonKeys.Type));
                    break;
                case ProtodefJsonKeys.CountType:
                    countType = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source, Member(path, ProtodefJsonKeys.CountType));
                    break;
                case ProtodefJsonKeys.Count:
                    count = ReadCount(property.Value, source, Member(path, ProtodefJsonKeys.Count));
                    break;
                default:
                    throw UnknownKey(property.Name, "an array", source, path);
            }
        }

        if (type is null)
            throw new JsonException($"An array has no required 'type' in '{Describe(source, path)}'.");

        return new ProtodefArray { Type = type, CountType = countType, Count = count };
    }

    private static ProtodefMapper ReadMapper(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A mapper payload must be an object in '{Describe(source, path)}'.");

        ProtodefType? type = null;
        var mappings = new Dictionary<string, string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a mapper", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.Type:
                    type = ReadType(property.Value, source, Member(path, ProtodefJsonKeys.Type));
                    break;
                case ProtodefJsonKeys.Mappings:
                    mappings = ReadMappings(property.Value, source, path);
                    break;
                default:
                    throw UnknownKey(property.Name, "a mapper", source, path);
            }
        }

        if (type is null)
            throw new JsonException($"A mapper has no required 'type' in '{Describe(source, path)}'.");

        return new ProtodefMapper(type, mappings);
    }

    private static Dictionary<string, string> ReadMappings(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"Mapper 'mappings' must be an object in '{Describe(source, path)}'.");

        var mappings = new Dictionary<string, string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mapping in payload.EnumerateObject())
        {
            if (!seen.Add(mapping.Name))
                throw new JsonException(
                    $"Duplicate mapper key '{mapping.Name}' in '{Describe(source, Member(path, ProtodefJsonKeys.Mappings))}'.");
            mappings[mapping.Name] = mapping.Value.GetString()!;
        }

        return mappings;
    }

    private static ProtodefSwitch ReadSwitch(JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A switch payload must be an object in '{Describe(source, path)}'.");

        string? compareTo = null;
        string? compareToValue = null;
        Dictionary<string, ProtodefType>? fields = null;
        ProtodefType? @default = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a switch", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.CompareTo:
                    compareTo = property.Value.GetString();
                    break;
                case ProtodefJsonKeys.CompareToValue:
                    compareToValue = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : property.Value.GetString();
                    break;
                case ProtodefJsonKeys.Fields:
                    fields = ReadSwitchFields(property.Value, source, path);
                    break;
                case ProtodefJsonKeys.Default:
                    @default = property.Value.ValueKind == JsonValueKind.Null
                        ? null
                        : ReadType(property.Value, source, Member(path, ProtodefJsonKeys.Default));
                    break;
                default:
                    throw UnknownKey(property.Name, "a switch", source, path);
            }
        }

        if (compareTo is null)
            throw new JsonException($"A switch has no required 'compareTo' in '{Describe(source, path)}'.");

        return new ProtodefSwitch
        {
            CompareTo = compareTo,
            CompareToValue = compareToValue,
            Fields = fields,
            Default = @default
        };
    }

    private static Dictionary<string, ProtodefType> ReadSwitchFields(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"Switch 'fields' must be an object in '{Describe(source, path)}'.");

        var fields = new Dictionary<string, ProtodefType>();
        foreach (var field in payload.EnumerateObject())
        {
            if (fields.ContainsKey(field.Name))
                throw new JsonException(
                    $"Duplicate switch field '{field.Name}' in '{Describe(source, Member(path, ProtodefJsonKeys.Fields))}'.");
            fields[field.Name] = ReadType(
                field.Value,
                source,
                Member(Member(path, ProtodefJsonKeys.Fields), field.Name));
        }

        return fields;
    }

    private static ProtodefTopBitSetTerminatedArray ReadTopBitSetTerminatedArray(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"A topBitSetTerminatedArray payload must be an object in '{Describe(source, path)}'.");

        return new ProtodefTopBitSetTerminatedArray
        {
            Type = ReadRequiredType(payload, ProtodefJsonKeys.Type, "topBitSetTerminatedArray", source, path)
        };
    }

    private static ProtodefRegistryEntryHolder ReadRegistryEntryHolder(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"A registryEntryHolder payload must be an object in '{Describe(source, path)}'.");

        string? baseName = null;
        ProtodefContainerField? otherwise = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a registryEntryHolder", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.BaseName:
                    baseName = property.Value.GetString();
                    break;
                case ProtodefJsonKeys.Otherwise:
                    otherwise = ReadContainerField(
                        property.Value,
                        source,
                        Member(path, ProtodefJsonKeys.Otherwise));
                    break;
                default:
                    throw UnknownKey(property.Name, "a registryEntryHolder", source, path);
            }
        }

        if (baseName is null)
            throw new JsonException(
                $"A registryEntryHolder has no required 'baseName' in '{Describe(source, path)}'.");
        if (otherwise is null)
            throw new JsonException(
                $"A registryEntryHolder has no required 'otherwise' in '{Describe(source, path)}'.");

        return new ProtodefRegistryEntryHolder { BaseName = baseName, Otherwise = otherwise };
    }

    private static ProtodefRegistryEntryHolderSet ReadRegistryEntryHolderSet(
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException(
                $"A registryEntryHolderSet payload must be an object in '{Describe(source, path)}'.");

        ProtodefContainerField? @base = null;
        ProtodefContainerField? otherwise = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a registryEntryHolderSet", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.Base:
                    @base = ReadContainerField(property.Value, source, Member(path, ProtodefJsonKeys.Base));
                    break;
                case ProtodefJsonKeys.Otherwise:
                    otherwise = ReadContainerField(property.Value, source, Member(path, ProtodefJsonKeys.Otherwise));
                    break;
                default:
                    throw UnknownKey(property.Name, "a registryEntryHolderSet", source, path);
            }
        }

        if (@base is null || otherwise is null)
            throw new JsonException(
                $"A registryEntryHolderSet needs 'base' and 'otherwise' in '{Describe(source, path)}'.");

        return new ProtodefRegistryEntryHolderSet { Base = @base, Otherwise = otherwise };
    }

    private static ProtodefLoop ReadLoop(string name, JsonElement payload, string? source, string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A loop payload must be an object in '{Describe(source, path)}'.");

        uint? endValue = null;
        ProtodefType? loopType = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, "a loop", source, path);
            switch (property.Name)
            {
                case ProtodefJsonKeys.EndVal:
                    endValue = property.Value.GetUInt32();
                    break;
                case ProtodefJsonKeys.Type:
                    loopType = ReadType(property.Value, source, Member(path, ProtodefJsonKeys.Type));
                    break;
                default:
                    throw UnknownKey(property.Name, "a loop", source, path);
            }
        }

        if (endValue is null)
            throw new JsonException($"Loop type '{name}' has no required 'endVal' in '{Describe(source, path)}'.");
        if (loopType is null)
            throw new JsonException($"Loop type '{name}' has no required 'type' in '{Describe(source, path)}'.");

        return new ProtodefLoop { LoopName = name, EndValue = endValue.Value, Type = loopType };
    }

    private static ProtodefCustomSwitch ReadCustomSwitch(
        string name,
        JsonElement payload,
        string? source,
        string? path)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            throw new JsonException($"A '{name}' payload must be an object in '{Describe(source, path)}'.");

        string? compareTo = null;
        var propertyCount = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, $"a '{name}'", source, path);
            propertyCount++;
            if (property.Name == ProtodefJsonKeys.CompareTo)
                compareTo = property.Value.GetString();
        }

        if (propertyCount != 1 || compareTo is null)
            throw new JsonException(
                $"'{name}' must be an object with a single 'compareTo' string in '{Describe(source, path)}'.");

        return new ProtodefCustomSwitch { Owner = name, CompareTo = compareTo };
    }

    private static JsonException UnknownType(string name, string? source, string? path) =>
        new($"Unknown ProtoDef type '{name}' in '{Describe(source, path)}'. Add it to ProtodefTypeNames if it is a real construct.");

    private static JsonException UnknownKey(string key, string construct, string? source, string? path) =>
        new($"Unknown key '{key}' in {construct} in '{Describe(source, path)}'.");

    private static void EnsureUnique(
        HashSet<string> seen,
        string key,
        string construct,
        string? source,
        string? path)
    {
        if (!seen.Add(key))
            throw new JsonException($"Duplicate key '{key}' in {construct} in '{Describe(source, path)}'.");
    }

    private static string Describe(string? source, string? path)
    {
        if (string.IsNullOrEmpty(path))
            return source ?? "<inline>";
        return source is null ? path : $"{source}: {path}";
    }

    private static string Member(string? path, string member) =>
        string.IsNullOrEmpty(path) ? member : $"{path}.{member}";

    private static string Index(string? path, int index) =>
        string.IsNullOrEmpty(path) ? $"[{index}]" : $"{path}[{index}]";

    private static object? ReadCount(JsonElement element, string? source, string? path) =>
        element.ValueKind switch
        {
            JsonValueKind.Number => element.GetInt32(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Null => null,
            _ => throw new JsonException(
                $"Unsupported count token {element.ValueKind} in '{Describe(source, path)}'.")
        };

    private static ProtodefType ReadRequiredType(
        JsonElement payload,
        string propertyName,
        string construct,
        string? source,
        string? path)
    {
        var found = payload.ValueKind == JsonValueKind.Object
            ? ReadOnlyProperty(payload, propertyName, construct, source, path)
            : null;

        if (found is not null)
            return found;

        throw new JsonException(
            $"A {construct} has no required '{propertyName}' in '{Describe(source, path)}'.");
    }

    private static ProtodefType? ReadOnlyProperty(
        JsonElement payload,
        string propertyName,
        string construct,
        string? source,
        string? path)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        ProtodefType? found = null;
        foreach (var property in payload.EnumerateObject())
        {
            EnsureUnique(seen, property.Name, construct, source, path);
            if (property.Name != propertyName)
                throw UnknownKey(property.Name, construct, source, path);
            if (property.Value.ValueKind == JsonValueKind.Null)
                throw new JsonException(
                    $"Required '{propertyName}' is null in '{Describe(source, path)}'.");
            found = ReadType(property.Value, source, Member(path, propertyName));
        }

        return found;
    }
}
