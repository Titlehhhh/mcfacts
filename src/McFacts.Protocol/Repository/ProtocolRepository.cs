using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using MinecraftData;
using ProtoCore;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Protocol.Repository;

public class ProtocolRepository : IProtocolRepository
{
    private readonly ProtocolRange _range;
    private readonly IReadOnlyDictionary<string, TypeHistory> _types;
    private readonly string[] _nativeTypes;

    private readonly ConcurrentDictionary<PacketKey, Lazy<PacketDefinition>> _packetCache = new();

    private readonly Lazy<PacketCatalogue> _packetCatalogue;

    public ProtocolRepository(
        ProtocolRange range,
        ProtocolCatalog map,
        IReadOnlyDictionary<string, TypeHistory> types)
    {
        _range = range;
        _types = types;
        _nativeTypes = HistoryBuilder.GetNativeTypeNames(map);
        _packetCatalogue = new Lazy<PacketCatalogue>(
            BuildPacketCatalogue,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets()
    {
        var catalogue = _packetCatalogue.Value;
        var packets = new Dictionary<string, Dictionary<string, PacketDefinition>>(StringComparer.Ordinal);

        foreach (var ns in catalogue.Namespaces)
            packets[ns] = new Dictionary<string, PacketDefinition>(StringComparer.Ordinal);

        foreach (var key in catalogue.Keys)
            packets[key.Namespace][key.Name] = GetPacket(key.Namespace, key.Name);

        return packets;
    }

    private PacketCatalogue BuildPacketCatalogue()
    {
        var packetTypes = new SortedDictionary<string, TypeHistory>(StringComparer.Ordinal);
        foreach (var key in _types.Keys)
            if (key.EndsWith("packet", StringComparison.OrdinalIgnoreCase))
                packetTypes[GetNamespace(key)] = _types[key];

        var keys = new List<PacketKey>();
        foreach (var (ns, packetType) in packetTypes)
            foreach (var name in PacketNames(packetType))
                keys.Add(new PacketKey(ns, name));

        return new PacketCatalogue(packetTypes.Keys.ToList(), keys);
    }

    private static SortedSet<string> PacketNames(TypeHistory packetType)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (_, node) in packetType.History)
        {
            if (node is null) continue;

            var container = (ProtodefContainer)node;
            var nameSwitch = container.GetField<ProtodefSwitch>("params");
            if (nameSwitch.Fields is null)
                throw new InvalidOperationException("nameSwitch.Fields is null");

            foreach (var name in nameSwitch.Fields.Keys)
                names.Add(name);
        }

        return names;
    }

    private sealed record PacketCatalogue(List<string> Namespaces, List<PacketKey> Keys)
    {
        public bool Contains(PacketKey key) => Keys.Contains(key);
    }

    public PacketDefinition GetPacket(string id)
    {
        if (TryGetPacket(id, out var packet))
            return packet;

        var parsed = ParsePacketId(id);
        if (parsed is null)
            throw new ProtocolNotFoundException($"Invalid packet id {id}");

        throw new ProtocolNotFoundException($"No packet found with id {parsed.Value.Namespace}.{parsed.Value.Name}");
    }

    public PacketDefinition GetPacket(string nameSpace, string name)
    {
        if (TryGetPacket(nameSpace, name, out var packet))
            return packet;

        throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");
    }

    private bool TryGetPacket(string id, out PacketDefinition packet)
    {
        var parsed = ParsePacketId(id);
        if (parsed is null)
        {
            packet = null!;
            return false;
        }

        return TryGetPacket(parsed.Value.Namespace, parsed.Value.Name, out packet);
    }

    private bool TryGetPacket(string nameSpace, string name, out PacketDefinition packet)
    {
        var key = new PacketKey(nameSpace, name);
        if (!_packetCatalogue.Value.Contains(key))
        {
            packet = null!;
            return false;
        }

        packet = GetCachedPacket(key);
        return true;
    }

    private PacketDefinition GetCachedPacket(PacketKey key) =>
        _packetCache.GetOrAdd(
            key,
            static (k, self) => new Lazy<PacketDefinition>(
                () => self.BuildSinglePacket(k.Namespace, k.Name),
                LazyThreadSafetyMode.ExecutionAndPublication),
            this).Value;

    private static (string Namespace, string Name)? ParsePacketId(string id)
    {
        var parts = id.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 3 ? ($"{parts[0]}.{parts[1]}", parts[2]) : null;
    }

    private PacketDefinition BuildSinglePacket(string nameSpace, string name)
    {
        var ranges = _types.TryGetValue($"{nameSpace}.packet", out var packetType)
            ? packetType.History
            : throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");

        var parts = new List<PacketDefinition.PacketPart>();
        var ids = new List<PacketIdEntry>();

        foreach (var kv in ranges)
        {
            if (kv.Value is null) continue;

            var cont = (ProtodefContainer)kv.Value;
            var idMapper = cont.GetField<ProtodefMapper>("name");
            var nameSwitch = cont.GetField<ProtodefSwitch>("params");

            if (nameSwitch.Fields is null)
                throw new InvalidOperationException("nameSwitch.Fields is null");

            if (!nameSwitch.Fields.TryGetValue(name, out var fieldType))
                continue;

            parts.Add(new PacketDefinition.PacketPart(
                kv.Key,
                name,
                CustomTypeName(nameSpace, name, kv.Key, "params", fieldType)));

            var hexId = FindHexId(idMapper, nameSpace, name);
            if (hexId is not null)
                ids.Add(new PacketIdEntry(kv.Key, hexId.Value));
        }

        if (parts.Count == 0)
            throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");

        return new PacketDefinition(nameSpace, name.Pascalize(), _types, parts, ids);
    }

    private static string? CustomTypeName(
        string nameSpace,
        string packetName,
        ProtocolRange range,
        string fieldName,
        ProtodefType fieldType)
    {
        if (fieldType.IsVoid())
            return null;

        if (fieldType is ProtodefCustomType customType)
            return customType.Name;

        throw new ProtocolDataException(
            $"Packet {nameSpace}.{packetName} field '{fieldName}' in range {range} " +
            $"must reference a named type, but is {fieldType.GetType().Name}");
    }

    private static int? FindHexId(ProtodefMapper idMapper, string nameSpace, string name)
    {
        foreach (var mapping in idMapper.Mappings)
        {
            if (mapping.Value is null || mapping.Value != name)
                continue;

            if (TryParseHexId(mapping.Key, out var value))
                return value;

            throw new ProtocolDataException(
                $"Invalid packet id mapping '{mapping.Key}' for packet {nameSpace}.{name}");
        }

        return null;
    }

    private static bool TryParseHexId(string key, out int value)
    {
        var text = key.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? key[2..] : key;
        return int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
    }

    public ProtocolRange GetSupportedProtocols()
    {
        return _range;
    }

    public IEnumerable<string> GetTypes()
    {
        return
            from key in _types.Keys
            let name = HistoryBuilder.NameFromPath(key)
            where !name.StartsWith("packet", StringComparison.OrdinalIgnoreCase)
            select key;
    }

    public IEnumerable<string> GetNativeTypes() => _nativeTypes;

    public TypeHistory GetTypeHistory(string id)
    {
        if (_types.TryGetValue(id, out var history))
            return history;

        throw new ProtocolNotFoundException($"No type found with name {id}");
    }

    public bool ContainsPacket(string id) => TryGetPacket(id, out _);

    internal static TypeHistory FindType(
        string ns,
        string name,
        IReadOnlyDictionary<string, TypeHistory> types)
    {
        var qualified = $"{ns}.{name}";

        var ids = new[]
        {
            TypeKey.Canonicalize(qualified),
            TypeKey.Canonicalize(name),
            qualified,
            $"{ns}.{name.Underscore()}",
            $"{ns}.{name.Pascalize()}",
            name,
            name.Underscore(),
            name.Pascalize()
        };

        foreach (var key in ids)
            if (types.TryGetValue(key, out var type))
                return type;

        throw new ProtocolNotFoundException($"No type found with name {name}");
    }

    private static string GetNamespace(string id)
    {
        var separator = id.LastIndexOf('.');

        if (separator <= 0)
            throw new ProtocolDataException($"Type id '{id}' has no namespace separator '.'");

        return id[..separator];
    }
}
