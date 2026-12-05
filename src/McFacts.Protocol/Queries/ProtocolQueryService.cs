using System;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Complexity;
using McFacts.Protocol.Repository;
using McFacts.Protocol.Serialization;
using MinecraftData;
using Protodef;

namespace McFacts.Protocol.Queries;

public sealed class ProtocolQueryService
{
    private readonly IProtocolRepository _repository;
    private readonly ComplexityThresholds _thresholds;
    private readonly TypeLookup _typeLookup;

    public ProtocolQueryService(
        IProtocolRepository repository,
        ComplexityThresholds? thresholds = null)
    {
        _repository = repository;
        _thresholds = thresholds ?? new ComplexityThresholds();
        _typeLookup = new TypeLookup(repository.GetTypes());
    }

    public IReadOnlyDictionary<string, string[]> GetPackets(string? filter = null)
    {
        var parsed = RecordFilter.Parse(filter);
        var packets = _repository.GetPackets()
            .ToDictionary(
                kv => kv.Key,
                kv => kv.Value
                    .Where(p => parsed.Matches($"{kv.Key}.{p.Key}"))
                    .Select(p => p.Key)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray());

        return packets
            .Where(kv => kv.Value.Length > 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    public string[] GetTypes(string? filter = null)
    {
        var parsed = RecordFilter.Parse(filter);
        return _repository.GetTypes()
            .Where(id => parsed.Matches(id))
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }

    public string[] GetNativeTypes() =>
        _repository.GetNativeTypes()
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

    public IReadOnlyDictionary<string, string[]> GetTypesByKind()
    {
        var grouped = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var typeId in _repository.GetTypes())
        {
            var kind = "unknown";
            var typeHistory = _repository.GetTypeHistory(typeId);
            foreach (var (_, protodefType) in typeHistory.History)
            {
                if (protodefType is null) continue;
                kind = ProtodefTypeAnalyzer.GetKindName(protodefType);
                break;
            }

            if (!grouped.TryGetValue(kind, out var values))
                grouped[kind] = values = new List<string>();
            values.Add(typeId);
        }

        return grouped.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.OrderBy(id => id, StringComparer.Ordinal).ToArray());
    }

    public SchemaResult GetPacketSchema(string id, OutputFormat format)
    {
        var packet = _repository.GetPacket(id);
        var supported = _repository.GetSupportedProtocols();
        var json = ProtocolSchemaSerializer.ToJsonNode(packet.History, supported);
        var score = PacketComplexityScorer.Compute(packet.History);

        return new SchemaResult(
            Id: id,
            Name: packet.Name,
            Schema: ProtocolSchemaSerializer.Serialize(json, format),
            ComplexityScore: score,
            Tier: _thresholds.Classify(score).ToLabel());
    }

    public SchemaResult GetTypeSchema(string id, OutputFormat format)
    {
        var canonical = _typeLookup.Resolve(id);
        var type = _repository.GetTypeHistory(canonical);
        var supported = _repository.GetSupportedProtocols();
        var json = ProtocolSchemaSerializer.ToJsonNode(type.History, supported);
        var score = PacketComplexityScorer.Compute(type.History);

        return new SchemaResult(
            Id: type.Id,
            Name: type.Name,
            Schema: ProtocolSchemaSerializer.Serialize(json, format),
            ComplexityScore: score,
            Tier: _thresholds.Classify(score).ToLabel());
    }

    public PacketIdsResult GetPacketIds(string id)
    {
        var packet = _repository.GetPacket(id);

        var ranges = new List<(ProtocolRange Range, int Id)>();
        foreach (var entry in packet.PacketIds.OrderBy(entry => entry.Range.From))
        {
            if (ranges.Count > 0
                && ranges[^1].Id == entry.Id
                && ranges[^1].Range.To + 1 == entry.Range.From)
            {
                ranges[^1] = (new ProtocolRange(ranges[^1].Range.From, entry.Range.To), entry.Id);
                continue;
            }

            ranges.Add((entry.Range, entry.Id));
        }

        return new PacketIdsResult(
            Id: id,
            Name: packet.Name,
            Ranges: ranges
                .Select(entry => new PacketIdRangeEntry(
                    Versions: entry.Range.ToString(),
                    Hex: $"0x{entry.Id:X2}",
                    Dec: entry.Id))
                .ToArray());
    }

    public PacketIdMapResult GetPacketIdMap(int protocolVersion, string? ns = null, string? direction = null)
    {
        var supported = _repository.GetSupportedProtocols();
        if (!supported.Contains(protocolVersion))
            throw new ProtocolNotFoundException(
                $"Protocol version {protocolVersion} is outside the supported range {supported}.");

        var entries = new List<PacketIdMapEntry>();
        foreach (var (packetNamespace, packetMap) in _repository.GetPackets())
        {
            if (!ProtodefTypeFacts.MatchesNamespace(packetNamespace, ns, direction)) continue;

            foreach (var (name, def) in packetMap)
            {
                var match = def.PacketIds.FirstOrDefault(entry => entry.Range.Contains(protocolVersion));
                if (match is null) continue;

                entries.Add(new PacketIdMapEntry(
                    Id: $"{packetNamespace}.{name}",
                    Hex: $"0x{match.Id:X2}",
                    Dec: match.Id));
            }
        }

        var ordered = entries
            .OrderBy(entry => entry.Id[..entry.Id.LastIndexOf('.')], StringComparer.Ordinal)
            .ThenBy(entry => entry.Dec)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ToArray();

        return new PacketIdMapResult(
            ProtocolVersion: protocolVersion,
            Ns: string.IsNullOrWhiteSpace(ns) ? null : ns,
            Direction: string.IsNullOrWhiteSpace(direction) ? null : direction,
            Count: ordered.Length,
            Packets: ordered);
    }

    public string[] GetPacketComposition(string id)
    {
        var packet = _repository.GetPacket(id);
        var composition = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (_, type) in packet.History)
        {
            if (type is null) continue;
            composition.UnionWith(ProtodefTypeAnalyzer.GetTypeComposition(type.CreatePrimitiveResolvedCopy()));
        }

        return composition.OrderBy(kind => kind, StringComparer.Ordinal).ToArray();
    }

    public ProtocolStats GetStats()
    {
        var byNamespace = new SortedDictionary<string, ProtocolNamespaceStats>(StringComparer.Ordinal);
        var packets = new List<ProtocolPacketStats>();
        var totals = TierTally.Empty;

        foreach (var (ns, packetMap) in _repository.GetPackets())
        {
            var counted = CountPackets(ns, packetMap, packets);
            if (counted is null)
                continue;

            byNamespace[ns] = counted;
            totals = totals.Plus(counted);
        }

        return new ProtocolStats(
            totals.Total,
            new ProtocolTierStats(totals.Tiny, totals.Easy, totals.Medium, totals.Heavy),
            byNamespace.Values.ToArray(),
            packets.OrderBy(packet => packet.Id, StringComparer.Ordinal).ToArray());
    }

    private ProtocolNamespaceStats? CountPackets(
        string ns,
        Dictionary<string, PacketDefinition> packetMap,
        List<ProtocolPacketStats> packets)
    {
        var tally = TierTally.Empty;
        foreach (var (name, def) in packetMap)
        {
            var score = PacketComplexityScorer.Compute(def.History);
            var tier = _thresholds.Classify(score);
            tally = tally.Count(tier);
            packets.Add(new ProtocolPacketStats($"{ns}.{name}", score, tier.ToLabel()));
        }

        return tally.ForNamespace(ns);
    }

    public BuildOrderResult GetBuildOrder()
    {
        var edges = new ProtocolUsageQueries(_repository).GetTypeDependencies();
        var names = edges.Select(edge => edge.Name).ToArray();
        var deps = edges.ToDictionary(
            edge => edge.Name,
            edge => (IReadOnlyList<string>)edge.Deps,
            StringComparer.Ordinal);
        var selfRecursive = edges.ToDictionary(edge => edge.Name, edge => edge.SelfRecursive, StringComparer.Ordinal);

        var score = new Dictionary<string, int>(StringComparer.Ordinal);
        var tier = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var computed = PacketComplexityScorer.Compute(_repository.GetTypeHistory(name).History);
            score[name] = computed;
            tier[name] = _thresholds.Classify(computed).ToLabel();
        }

        var sccs = TarjanScc(names, deps);
        var sccOf = MapComponents(sccs);
        var compDeps = BuildComponentDependencies(names, deps, sccOf, sccs.Count);
        var compLayer = ComputeLayers(compDeps, sccs.Count);
        var sccMinScore = MinScorePerComponent(sccs, score);
        var ordered = OrderNames(names, sccOf, compLayer, sccMinScore, score);
        var groupRemap = RemapGroups(ordered, sccOf);

        var entries = ordered
            .Select(name => new BuildOrderEntry(
                Name: name,
                Layer: compLayer[sccOf[name]],
                Group: groupRemap[sccOf[name]],
                Recursive: sccs[sccOf[name]].Count > 1 || selfRecursive[name],
                Score: score[name],
                Tier: tier[name],
                Deps: deps[name]))
            .ToArray();

        var layerCount = entries.Length == 0 ? 0 : entries.Max(entry => entry.Layer) + 1;
        return new BuildOrderResult(entries.Length, layerCount, entries);
    }

    private static Dictionary<string, int> MapComponents(IReadOnlyList<List<string>> components)
    {
        var componentOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < components.Count; i++)
            foreach (var name in components[i])
                componentOf[name] = i;

        return componentOf;
    }

    private static Dictionary<int, HashSet<int>> BuildComponentDependencies(
        IReadOnlyList<string> names,
        IReadOnlyDictionary<string, IReadOnlyList<string>> deps,
        IReadOnlyDictionary<string, int> componentOf,
        int componentCount)
    {
        var componentDeps = new Dictionary<int, HashSet<int>>();
        for (var i = 0; i < componentCount; i++)
            componentDeps[i] = new HashSet<int>();

        foreach (var name in names)
            AddComponentDependencies(componentDeps, name, deps[name], componentOf);

        return componentDeps;
    }

    private static void AddComponentDependencies(
        Dictionary<int, HashSet<int>> componentDeps,
        string name,
        IReadOnlyList<string> dependencies,
        IReadOnlyDictionary<string, int> componentOf)
    {
        foreach (var dep in dependencies)
            if (componentOf[dep] != componentOf[name])
                componentDeps[componentOf[name]].Add(componentOf[dep]);
    }

    private static Dictionary<int, int> ComputeLayers(
        IReadOnlyDictionary<int, HashSet<int>> componentDeps,
        int componentCount)
    {
        var layers = new Dictionary<int, int>();

        int LayerOf(int component)
        {
            if (layers.TryGetValue(component, out var cached)) return cached;
            var max = -1;
            foreach (var dep in componentDeps[component]) max = Math.Max(max, LayerOf(dep));
            return layers[component] = max + 1;
        }

        for (var i = 0; i < componentCount; i++) LayerOf(i);

        return layers;
    }

    private static Dictionary<int, int> MinScorePerComponent(
        IReadOnlyList<List<string>> components,
        IReadOnlyDictionary<string, int> score)
    {
        var minScore = new Dictionary<int, int>();
        for (var i = 0; i < components.Count; i++)
            minScore[i] = components[i].Min(name => score[name]);

        return minScore;
    }

    private static string[] OrderNames(
        IEnumerable<string> names,
        IReadOnlyDictionary<string, int> componentOf,
        IReadOnlyDictionary<int, int> componentLayer,
        IReadOnlyDictionary<int, int> componentMinScore,
        IReadOnlyDictionary<string, int> score) =>
        names
            .OrderBy(name => componentLayer[componentOf[name]])
            .ThenBy(name => componentMinScore[componentOf[name]])
            .ThenBy(name => componentOf[name])
            .ThenBy(name => score[name])
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToArray();

    private static Dictionary<int, int> RemapGroups(
        IEnumerable<string> ordered,
        IReadOnlyDictionary<string, int> componentOf)
    {
        var remap = new Dictionary<int, int>();
        var nextGroup = 0;
        foreach (var name in ordered)
        {
            if (remap.ContainsKey(componentOf[name]))
                continue;

            remap[componentOf[name]] = nextGroup;
            nextGroup++;
        }

        return remap;
    }

    private static List<List<string>> TarjanScc(
        IReadOnlyList<string> nodes,
        IReadOnlyDictionary<string, IReadOnlyList<string>> adjacency)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var components = new List<List<string>>();
        var counter = 0;

        void StrongConnect(string v)
        {
            index[v] = counter;
            low[v] = counter;
            counter++;
            stack.Push(v);
            onStack.Add(v);

            foreach (var w in adjacency[v])
            {
                if (!index.ContainsKey(w))
                {
                    StrongConnect(w);
                    low[v] = Math.Min(low[v], low[w]);
                }
                else if (onStack.Contains(w))
                {
                    low[v] = Math.Min(low[v], index[w]);
                }
            }

            if (low[v] != index[v]) return;

            var component = new List<string>();
            string popped;
            do
            {
                popped = stack.Pop();
                onStack.Remove(popped);
                component.Add(popped);
            } while (!string.Equals(popped, v, StringComparison.Ordinal));
            components.Add(component);
        }

        foreach (var node in nodes)
            if (!index.ContainsKey(node))
                StrongConnect(node);

        return components;
    }

    private readonly record struct TierTally(int Total, int Tiny, int Easy, int Medium, int Heavy)
    {
        public static TierTally Empty { get; } = new(0, 0, 0, 0, 0);

        public TierTally Count(ComplexityTier tier) => tier switch
        {
            ComplexityTier.Tiny => this with { Total = Total + 1, Tiny = Tiny + 1 },
            ComplexityTier.Easy => this with { Total = Total + 1, Easy = Easy + 1 },
            ComplexityTier.Medium => this with { Total = Total + 1, Medium = Medium + 1 },
            _ => this with { Total = Total + 1, Heavy = Heavy + 1 }
        };

        public TierTally Plus(ProtocolNamespaceStats other) =>
            new(
                Total + other.Total,
                Tiny + other.Tiny,
                Easy + other.Easy,
                Medium + other.Medium,
                Heavy + other.Heavy);

        public ProtocolNamespaceStats? ForNamespace(string ns) =>
            Total == 0 ? null : new ProtocolNamespaceStats(ns, Total, Tiny, Easy, Medium, Heavy);
    }
}
