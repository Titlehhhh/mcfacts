using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Humanizer;
using ProtoCore;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Protocol.Repository;

public record PacketIdEntry(ProtocolRange Range, int Id);

public class PacketDefinition
{
    private readonly string _namespace;
    private readonly TypeHistory? _eagerHistory;
    private readonly IReadOnlyDictionary<string, TypeHistory>? _types;
    private readonly List<PacketPart> _parts = new();
    private readonly Lazy<Dictionary<ProtocolRange, ProtodefType?>> _history;

    public PacketDefinition(string ns, string name, TypeHistory history)
    {
        Namespace = ns;
        Name = name;
        _namespace = ns;
        _eagerHistory = history;
        _history = new Lazy<Dictionary<ProtocolRange, ProtodefType?>>(
            () => history.History,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// Creates a definition whose version history is assembled from <paramref name="parts"/> on
    /// first access. <paramref name="types"/> supplies the named types the packet fields reference.
    /// </summary>
    internal PacketDefinition(string ns, string name, IReadOnlyDictionary<string, TypeHistory> types)
    {
        Namespace = ns;
        Name = name;
        _namespace = ns;
        _types = types;
        _history = new Lazy<Dictionary<ProtocolRange, ProtodefType?>>(
            BuildHistory,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string Namespace { get; set; }
    public string Name { get; set; }

    public Dictionary<ProtocolRange, ProtodefType?> History => _history.Value;

    /// <summary>Hex packet ID per mapper version range. Multiple entries if ID changed between versions.</summary>
    public List<PacketIdEntry> PacketIds { get; } = new();

    /// <summary>Records one version range's field so the merged history can be deferred.</summary>
    internal void AddPart(ProtocolRange range, string fieldKey, string? customTypeName)
    {
        _parts.Add(new PacketPart(range, fieldKey, customTypeName));
    }

    private Dictionary<ProtocolRange, ProtodefType?> BuildHistory()
    {
        if (_eagerHistory is not null)
            return _eagerHistory.History;

        TypeHistory? merged = null;

        foreach (var part in _parts)
        {
            var found = part.CustomTypeName is null
                ? new TypeHistory
                {
                    Name = Name,
                    Id = part.FieldKey,
                    History = { { part.Range, new ProtodefVoid() } }
                }
                : ProtocolRepository.FindType(_namespace, part.CustomTypeName, _types!);

            merged = merged is null ? found : HistoryBuilder.MergeTypeHistories(merged, found);
        }

        return merged?.History ?? new Dictionary<ProtocolRange, ProtodefType?>();
    }

    private readonly record struct PacketPart(ProtocolRange Range, string FieldKey, string? CustomTypeName);
}

public class ProtocolRepository : IProtocolRepository
{
    private readonly ProtocolMap _map;

    private readonly ProtocolRange _range;
    private readonly IReadOnlyDictionary<string, TypeHistory> _types;
    private readonly string[] _nativeTypes;

    // Packet definitions are built on demand: a single packet for GetPacket(id), or every
    // namespace at once for GetPackets(). Both caches are safe to populate from several threads.
    private readonly Lazy<Dictionary<string, Dictionary<string, PacketDefinition>>> _packets;
    private readonly ConcurrentDictionary<string, Lazy<PacketDefinition>> _packetCache =
        new(StringComparer.Ordinal);

    public ProtocolRepository(
        ProtocolRange range,
        ProtocolMap map,
        IReadOnlyDictionary<string, TypeHistory> types,
        IReadOnlyList<string>? nativeTypes = null)
    {
        _range = range;
        _map = map;
        _types = types;
        // A precomputed model carries the native type names with it: computing them means
        // walking every parsed protocol, which the cache path does not have to pay.
        _nativeTypes = nativeTypes?.ToArray() ?? HistoryBuilder.GetNativeTypeNames(map);
        _packets = new Lazy<Dictionary<string, Dictionary<string, PacketDefinition>>>(
            BuildAllPackets,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets()
    {
        return _packets.Value;
    }

    private Dictionary<string, Dictionary<string, PacketDefinition>> BuildAllPackets()
    {
        var packets = new Dictionary<string, Dictionary<string, PacketDefinition>>();

        // The eager build walked the type-history FrozenDictionary, so the namespace order
        // followed its (hash-based) enumeration order. Reproduce that order over the same key
        // set so `packets` output stays byte-for-byte identical.
        var order = _types.Keys.ToFrozenDictionary(key => key, _ => true);

        foreach (var key in order.Keys)
        {
            if (!key.EndsWith("packet", StringComparison.OrdinalIgnoreCase))
                continue;

            var history = _types[key];
            var ns = GetNamespace(history.Id);
            packets[ns] = BuildPackets(ns, history.History, _types);
        }

        return packets;
    }

    public PacketDefinition GetPacket(string id)
    {
        var parts = id.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length != 3) throw new ArgumentException($"Invalid packet id {id}");

        var ns = $"{parts[0]}.{parts[1]}";
        return GetPacket(ns, parts[2]);
    }

    public PacketDefinition GetPacket(string nameSpace, string name)
    {
        // Once the full map exists, reuse it; otherwise resolve just the requested packet.
        if (_packets.IsValueCreated)
            return _packets.Value[nameSpace][name];

        return _packetCache.GetOrAdd(
            $"{nameSpace}.{name}",
            static (_, state) => new Lazy<PacketDefinition>(
                () => state.self.BuildSinglePacket(state.nameSpace, state.name),
                LazyThreadSafetyMode.ExecutionAndPublication),
            (self: this, nameSpace, name)).Value;
    }

    private PacketDefinition BuildSinglePacket(string nameSpace, string name)
    {
        var ranges = _types[$"{nameSpace}.packet"].History;

        PacketDefinition? packet = null;

        foreach (var kv in ranges)
        {
            if (kv.Value is null) continue;

            var cont = (ProtodefContainer)kv.Value;
            var idMapper = cont.GetFiled<ProtodefMapper>("name");
            var nameSwitch = cont.GetFiled<ProtodefSwitch>("params");

            if (nameSwitch.Fields is null)
                throw new InvalidOperationException("nameSwitch.Fields is null");

            if (!nameSwitch.Fields.TryGetValue(name, out var fieldType))
                continue;

            packet ??= new PacketDefinition(nameSpace, name.Pascalize(), _types);
            packet.AddPart(kv.Key, name, CustomTypeName(fieldType));

            var hexId = FindHexId(idMapper, name);
            if (hexId is not null)
                packet.PacketIds.Add(new PacketIdEntry(kv.Key, hexId.Value));
        }

        if (packet is null)
            throw new KeyNotFoundException($"No packet found with id {nameSpace}.{name}");

        return packet;
    }

    private static string? CustomTypeName(ProtodefType fieldType) =>
        fieldType.IsVoid() ? null : (fieldType as ProtodefCustomType)!.Name;

    private static int? FindHexId(ProtodefMapper idMapper, string name)
    {
        foreach (var mapping in idMapper.Mappings)
            if (mapping.Value is not null && mapping.Value == name)
                return Convert.ToInt32(mapping.Key, 16);

        return null;
    }

    public ProtocolRange GetSupportedProtocols()
    {
        return _range;
    }

    public IReadOnlyList<ProtocolVersionEntry> GetVersions()
    {
        return _map.Protocols
            .Select(kv => new ProtocolVersionEntry(kv.Key, kv.Value.MinecraftVersions.ToArray()))
            .ToArray();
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

    public IEnumerable<string> GetPacketMappers()
    {
        return
            from key in _types.Keys
            let name = HistoryBuilder.NameFromPath(key)
            where name.Equals("packet", StringComparison.OrdinalIgnoreCase)
            select key;
    }

    public TypeHistory GetTypeHistory(string id)
    {
        return _types[id];
    }

    public bool ContainsPacket(string id)
    {
        try
        {
            GetPacket(id);
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    private Dictionary<string, PacketDefinition> BuildPackets(
        string ns,
        Dictionary<ProtocolRange, ProtodefType?> ranges,
        IReadOnlyDictionary<string, TypeHistory> types)
    {
        Dictionary<string, PacketDefinition> packets = new();

        foreach (var kv in ranges)
        {
            if (kv.Value is null) continue;

            var cont = (ProtodefContainer)kv.Value;
            var idMapper = cont.GetFiled<ProtodefMapper>("name");
            var nameSwitch = cont.GetFiled<ProtodefSwitch>("params");

            // Reverse lookup: canonicalName → hexId for this range
            var nameToHexId = idMapper.Mappings
                .Where(m => m.Value is not null)
                .ToDictionary(
                    m => m.Value!, // "face_player"
                    m => Convert.ToInt32(m.Key, 16)); // 0x3F

            if (nameSwitch.Fields is null)
                throw new InvalidOperationException("nameSwitch.Fields is null");

            foreach (var p in nameSwitch.Fields)
            {
                if (!packets.TryGetValue(p.Key, out var definition))
                {
                    definition = new PacketDefinition(ns, p.Key.Pascalize(), types);
                    packets[p.Key] = definition;
                }

                definition.AddPart(kv.Key, p.Key, CustomTypeName(p.Value));

                // Store hex ID for this version range
                if (nameToHexId.TryGetValue(p.Key, out var hexId))
                    definition.PacketIds.Add(new PacketIdEntry(kv.Key, hexId));
            }
        }

        return packets;
    }

    internal static TypeHistory FindType(
        string ns,
        string name,
        IReadOnlyDictionary<string, TypeHistory> types)
    {
        var ids = new[]
        {
            $"{ns}.{name.Underscore()}",
            $"{ns}.{name.Pascalize()}",
            $"{name.Underscore()}",
            $"{name.Pascalize()}"
        };

        foreach (var key in ids)
            if (types.TryGetValue(key, out var type))
                return type;

        throw new KeyNotFoundException($"No type found with name {name}");
    }

    private static string GetNamespace(string id)
    {
        return id[..id.LastIndexOf('.')];
    }
}
