using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Humanizer;
using MinecraftData;
using ProtoCore;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Protocol.Repository;

public record PacketIdEntry(ProtocolRange Range, int Id);

/// <summary>Identity of one packet in the repository's single definition cache.</summary>
internal readonly record struct PacketKey(string Namespace, string Name);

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
    private readonly ProtocolCatalog _map;

    private readonly ProtocolRange _range;
    private readonly IReadOnlyDictionary<string, TypeHistory> _types;
    private readonly string[] _nativeTypes;

    // One cache for both entry points: GetPacket(name) fills in a single definition, GetPackets()
    // resolves the sorted key list through the same cache. A packet built by either path is the
    // same object, and the key list is sorted explicitly rather than following hash buckets.
    private readonly ConcurrentDictionary<PacketKey, Lazy<PacketDefinition>> _packetCache = new();

    private readonly Lazy<PacketCatalogue> _packetCatalogue;

    public ProtocolRepository(
        ProtocolRange range,
        ProtocolCatalog map,
        IReadOnlyDictionary<string, TypeHistory> types,
        IReadOnlyList<string>? nativeTypes = null)
    {
        _range = range;
        _map = map;
        _types = types;
        // A precomputed model carries the native type names with it: computing them means
        // walking every parsed protocol, which the cache path does not have to pay.
        _nativeTypes = nativeTypes?.ToArray() ?? HistoryBuilder.GetNativeTypeNames(map);
        _packetCatalogue = new Lazy<PacketCatalogue>(
            BuildPacketCatalogue,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// Every packet definition, grouped by namespace. Namespaces and packet names are emitted in
    /// <see cref="StringComparer.Ordinal"/> order; the definitions come from the same cache as
    /// <see cref="GetPacket(string, string)"/>, so the two entry points share instances.
    /// </summary>
    public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets()
    {
        var catalogue = _packetCatalogue.Value;
        var packets = new Dictionary<string, Dictionary<string, PacketDefinition>>(StringComparer.Ordinal);

        // A namespace whose packet switch has no fields still appears, exactly as the old
        // full-map build produced it; commands such as `stats` report it with total zero.
        foreach (var ns in catalogue.Namespaces)
            packets[ns] = new Dictionary<string, PacketDefinition>(StringComparer.Ordinal);

        foreach (var key in catalogue.Keys)
            packets[key.Namespace][key.Name] = GetPacket(key.Namespace, key.Name);

        return packets;
    }

    /// <summary>
    /// Packet namespaces and packet keys in output order: namespaces ordinal, then packet names
    /// ordinal. The model is scanned once; definitions are built lazily by <see cref="GetPacket"/>.
    /// </summary>
    private PacketCatalogue BuildPacketCatalogue()
    {
        var packetTypes = new SortedDictionary<string, TypeHistory>(StringComparer.Ordinal);
        foreach (var key in _types.Keys)
            if (key.EndsWith("packet", StringComparison.OrdinalIgnoreCase))
                packetTypes[GetNamespace(key)] = _types[key];

        var keys = new List<PacketKey>();
        foreach (var (ns, packetType) in packetTypes)
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var (_, node) in packetType.History)
            {
                if (node is null) continue;

                var container = (ProtodefContainer)node;
                var nameSwitch = container.GetFiled<ProtodefSwitch>("params");
                if (nameSwitch.Fields is null)
                    throw new InvalidOperationException("nameSwitch.Fields is null");

                foreach (var name in nameSwitch.Fields.Keys)
                    names.Add(name);
            }

            foreach (var name in names)
                keys.Add(new PacketKey(ns, name));
        }

        return new PacketCatalogue(packetTypes.Keys.ToList(), keys);
    }

    private sealed record PacketCatalogue(List<string> Namespaces, List<PacketKey> Keys);

    public PacketDefinition GetPacket(string id)
    {
        var parts = id.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length != 3) throw new ProtocolNotFoundException($"Invalid packet id {id}");

        var ns = $"{parts[0]}.{parts[1]}";
        return GetPacket(ns, parts[2]);
    }

    public PacketDefinition GetPacket(string nameSpace, string name)
    {
        var key = new PacketKey(nameSpace, name);

        // A single cache for both entry points: GetPackets() resolves its keys through this
        // method, so a definition built by one path is never duplicated by the other.
        return _packetCache.GetOrAdd(
            key,
            static (k, self) => new Lazy<PacketDefinition>(
                () => self.BuildSinglePacket(k.Namespace, k.Name),
                LazyThreadSafetyMode.ExecutionAndPublication),
            this).Value;
    }

    private PacketDefinition BuildSinglePacket(string nameSpace, string name)
    {
        var ranges = _types.TryGetValue($"{nameSpace}.packet", out var packetType)
            ? packetType.History
            : throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");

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
            throw new ProtocolNotFoundException($"No packet found with id {nameSpace}.{name}");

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
        if (_types.TryGetValue(id, out var history))
            return history;

        throw new ProtocolNotFoundException($"No type found with name {id}");
    }

    public bool ContainsPacket(string id)
    {
        try
        {
            GetPacket(id);
            return true;
        }
        catch (ProtocolNotFoundException)
        {
            return false;
        }
    }

    internal static TypeHistory FindType(
        string ns,
        string name,
        IReadOnlyDictionary<string, TypeHistory> types)
    {
        var qualified = $"{ns}.{name}";

        // The canonical candidates come first: a history group key is built with
        // TypeKey.Canonicalize, so this is the lookup that has to agree with the grouping.
        // The raw/Underscore/Pascalize forms keep the historical lookups working.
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
        return id[..id.LastIndexOf('.')];
    }
}
