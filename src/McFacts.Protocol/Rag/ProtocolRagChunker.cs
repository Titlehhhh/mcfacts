using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using McFacts.Protocol.Complexity;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Enumerable;

namespace McFacts.Protocol.Rag;

public sealed partial class ProtocolRagChunker
{
    public const string AllKind = "all";
    public const string PacketKind = "packet";
    public const string TypeKind = "type";
    private const int NodeVisitMaxDepth = 128;
    private const string ContentHashFormatVersion = "rag-chunk/2";
    private const string RangePathPrefix = "range/";
    private const string VersionRangeChunkKind = "version-range";
    private const string OwnerHeader = "owner: ";
    private const string ChunkHeader = "chunk: ";
    private const string PathHeader = "path: ";
    private const string VersionRangeHeader = "version range: ";
    private const string UnnamedSegment = "_";
    private const char FilterTokenSeparator = '|';

    private static readonly FrozenDictionary<string, ProtocolRagOwnerKind> OwnerKinds =
        new Dictionary<string, ProtocolRagOwnerKind>(StringComparer.OrdinalIgnoreCase)
        {
            [AllKind] = ProtocolRagOwnerKind.All,
            [PacketKind] = ProtocolRagOwnerKind.Packet,
            [TypeKind] = ProtocolRagOwnerKind.Type
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private readonly IProtocolRepository _repository;
    private readonly ComplexityThresholds _thresholds;
    private readonly ProtocolRagChunkOptions _options;

    public ProtocolRagChunker(
        IProtocolRepository repository,
        ComplexityThresholds? thresholds = null,
        ProtocolRagChunkOptions? options = null)
    {
        _repository = repository;
        _thresholds = thresholds ?? new ComplexityThresholds();
        _options = options ?? new ProtocolRagChunkOptions();
    }

    public ProtocolRagChunkSet BuildChunks(string kind = AllKind, string? filter = null) =>
        BuildChunks(ParseOwnerKind(kind), filter);

    public ProtocolRagChunkSet BuildChunks(ProtocolRagOwnerKind kind, string? filter = null)
    {
        var chunks = new List<ProtocolRagChunk>();

        if (kind is ProtocolRagOwnerKind.All or ProtocolRagOwnerKind.Packet)
        {
            foreach (var (ns, packets) in _repository.GetPackets().OrderBy(x => x.Key, StringComparer.Ordinal))
            foreach (var (packetName, packet) in packets.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var ownerId = $"{ns}.{packetName}";
                if (!MatchesFilter(ownerId, filter)) continue;
                chunks.AddRange(BuildPacketChunks(ownerId, packet));
            }
        }

        if (kind is ProtocolRagOwnerKind.All or ProtocolRagOwnerKind.Type)
        {
            foreach (var typeId in _repository.GetTypes().OrderBy(x => x, StringComparer.Ordinal))
            {
                if (!MatchesFilter(typeId, filter)) continue;
                chunks.AddRange(BuildTypeChunks(typeId));
            }
        }

        return new ProtocolRagChunkSet(chunks);
    }

    public IReadOnlyList<ProtocolRagChunk> BuildPacketChunks(string ownerId)
    {
        return BuildPacketChunks(ownerId, _repository.GetPacket(ownerId));
    }

    public IReadOnlyList<ProtocolRagChunk> BuildTypeChunks(string ownerId)
    {
        var history = _repository.GetTypeHistory(ownerId);
        var score = PacketComplexityScorer.Compute(history.History);
        return BuildOwnerChunks(
            ownerKind: TypeKind,
            ownerId: ownerId,
            displayName: history.Name,
            history: history.History,
            tier: _thresholds.Classify(score).ToLabel());
    }

    private IReadOnlyList<ProtocolRagChunk> BuildPacketChunks(string ownerId, PacketDefinition packet)
    {
        var score = PacketComplexityScorer.Compute(packet.History);
        return BuildOwnerChunks(
            ownerKind: PacketKind,
            ownerId: ownerId,
            displayName: packet.Name,
            history: packet.History,
            tier: _thresholds.Classify(score).ToLabel());
    }

    private IReadOnlyList<ProtocolRagChunk> BuildOwnerChunks(
        string ownerKind,
        string ownerId,
        string displayName,
        IReadOnlyDictionary<ProtocolRange, ProtodefType?> history,
        string tier)
    {
        var ranges = history
            .OrderBy(x => x.Key.From)
            .ThenBy(x => x.Key.To)
            .Select(x => PrepareRange(x.Key, x.Value))
            .ToArray();

        var ownerFields = new HashSet<string>(StringComparer.Ordinal);
        var ownerKinds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawType in history.Values.Where(x => x is not null))
        {
            var facts = CollectFacts(rawType!);
            ownerFields.UnionWith(facts.Fields);
            ownerKinds.UnionWith(facts.Kinds);
        }

        var fieldList = SortedUnique(ownerFields);
        var kindList = SortedUnique(ownerKinds);
        var categories = ClassifyCategories(history, fieldList, kindList);
        var hints = ClassifySemantic(ownerId, fieldList, kindList);
        var chunks = new List<ProtocolRagChunk>();

        chunks.Add(MakeChunk(
            ownerKind,
            ownerId,
            "owner-summary",
            "summary",
            "all",
            fieldList,
            kindList,
            categories,
            hints,
            $"{ownerKind} {ownerId} name={displayName} tier={tier} ranges={string.Join(", ", ranges.Select(x => x.Label))}"));

        foreach (var range in ranges)
        {
            if (range.Type is null)
            {
                chunks.Add(MakeChunk(
                    ownerKind,
                    ownerId,
                    VersionRangeChunkKind,
                    $"{RangePathPrefix}{range.Label}",
                    range.Label,
                    [],
                    ["null"],
                    [.. categories, "version-null"],
                    hints,
                    $"range {range.Label} is null"));
                continue;
            }

            var topFields = range.Type is ProtodefContainer container
                ? container.Fields.OrderBy(f => f.Name ?? "", StringComparer.Ordinal).ToArray()
                : [];

            chunks.Add(MakeChunk(
                ownerKind,
                ownerId,
                VersionRangeChunkKind,
                $"{RangePathPrefix}{range.Label}",
                range.Label,
                range.Fields,
                range.Kinds,
                categories,
                hints,
                $"range {range.Label} root={DescribeType(range.Type)} topFields={string.Join(", ", topFields.Select(f => f.Name))}"));

            AddFieldBatches(chunks, ownerKind, ownerId, range.Label, topFields, categories, hints);
            VisitRange(chunks, ownerKind, ownerId, range.Label, range.Type, $"{RangePathPrefix}{range.Label}", categories, hints);
        }

        return chunks
            .DistinctBy(chunk => chunk.Id, StringComparer.Ordinal)
            .OrderBy(chunk => chunk.Id, StringComparer.Ordinal)
            .ToArray();
    }

    private static (ProtocolRange Range, string Label, ProtodefType? Type, HashSet<string> Fields, HashSet<string> Kinds) PrepareRange(
        ProtocolRange range,
        ProtodefType? rawType)
    {
        var label = ProtodefTypeFacts.RangeLabel(range);
        if (rawType is null)
            return (range, label, null, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

        var type = rawType.CreatePrimitiveResolvedCopy();
        var facts = CollectFacts(type);
        return (range, label, type, facts.Fields, facts.Kinds);
    }

    private static (HashSet<string> Fields, HashSet<string> Kinds) CollectFacts(ProtodefType root)
    {
        var fields = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<ProtodefType>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var node = pending.Pop();
            kinds.Add(ProtodefTypeFacts.KindName(node));
            AddFieldNames(node, fields);

            foreach (var (_, child) in node.Children)
                pending.Push(child);
        }

        return (fields, kinds);
    }

    private static void AddFieldNames(ProtodefType node, HashSet<string> fields)
    {
        if (node is not ProtodefContainer container) return;

        foreach (var field in container.Fields)
            if (!string.IsNullOrWhiteSpace(field.Name))
                fields.Add(field.Name!);
    }

    private void AddFieldBatches(
        List<ProtocolRagChunk> chunks,
        string ownerKind,
        string ownerId,
        string rangeLabel,
        IReadOnlyList<ProtodefContainerField> fields,
        string[] categories,
        string[] hints)
    {
        if (fields.Count <= _options.FieldBatchSize) return;

        for (var offset = 0; offset < fields.Count; offset += _options.FieldBatchSize)
        {
            var batch = fields.Skip(offset).Take(_options.FieldBatchSize).ToArray();
            chunks.Add(MakeChunk(
                ownerKind,
                ownerId,
                "field-batch",
                $"{RangePathPrefix}{rangeLabel}/fields-{offset / _options.FieldBatchSize + 1}",
                rangeLabel,
                batch.Select(f => f.Name ?? UnnamedSegment),
                batch.SelectMany(f => CollectKinds(f.Type)),
                [.. categories, "field-batch"],
                hints,
                string.Join("; ", batch.Select(f => $"{f.Name}: {DescribeType(f.Type)}"))));
        }
    }

    private void VisitRange(
        List<ProtocolRagChunk> chunks,
        string ownerKind,
        string ownerId,
        string rangeLabel,
        ProtodefType root,
        string rootPath,
        string[] ownerCategories,
        string[] ownerHints)
    {
        Walk(root, rootPath, 0);

        (HashSet<string> Fields, HashSet<string> Kinds) Walk(ProtodefType node, string path, int depth)
        {
            var fields = new HashSet<string>(StringComparer.Ordinal);
            var kinds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (key, child) in node.Children)
            {
                var childFacts = Walk(child, SlashChildPath(path, key), depth + 1);
                if (childFacts.Fields.Count > fields.Count)
                    (fields, childFacts.Fields) = (childFacts.Fields, fields);
                fields.UnionWith(childFacts.Fields);
                if (childFacts.Kinds.Count > kinds.Count)
                    (kinds, childFacts.Kinds) = (childFacts.Kinds, kinds);
                kinds.UnionWith(childFacts.Kinds);
            }

            if (node is ProtodefContainer container)
                foreach (var field in container.Fields)
                    if (!string.IsNullOrWhiteSpace(field.Name))
                        fields.Add(field.Name!);

            kinds.Add(ProtodefTypeFacts.KindName(node));

            if (depth <= NodeVisitMaxDepth)
            {
                var kind = ProtodefTypeFacts.KindName(node);

                if (ShouldEmitNode(node, path))
                {
                    var categories = ProtodefTypeFacts.IsShape(kind)
                        ? [.. ownerCategories, $"has-{kind}"]
                        : ownerCategories;

                    chunks.Add(MakeChunk(
                        ownerKind,
                        ownerId,
                        ChunkKind(kind),
                        path,
                        rangeLabel,
                        fields,
                        kinds,
                        categories,
                        ownerHints,
                        DescribeType(node)));
                }

                AddCaseBatches(chunks, ownerKind, ownerId, rangeLabel, node, path, ownerCategories, ownerHints);
            }

            return (fields, kinds);
        }
    }

    private static string SlashChildPath(string path, string? childKey) =>
        string.IsNullOrWhiteSpace(childKey)
            ? $"{path}/{UnnamedSegment}"
            : $"{path}/{EscapePathPart(childKey)}";

    private void AddCaseBatches(
        List<ProtocolRagChunk> chunks,
        string ownerKind,
        string ownerId,
        string rangeLabel,
        ProtodefType type,
        string path,
        string[] categories,
        string[] hints)
    {
        if (type is ProtodefSwitch sw && sw.Fields is not null && sw.Fields.Count > _options.CaseBatchSize)
        {
            AddCaseBatches(chunks, ownerKind, ownerId, rangeLabel, "switch-case-batch", path, sw.Fields.Keys, categories, hints);
        }

        if (type is ProtodefMapper mapper && mapper.Mappings.Count > _options.CaseBatchSize)
        {
            AddCaseBatches(
                chunks,
                ownerKind,
                ownerId,
                rangeLabel,
                "mapper-case-batch",
                path,
                mapper.Mappings.Select(kv => $"{kv.Key}->{kv.Value}"),
                categories,
                hints);
        }
    }

    private void AddCaseBatches(
        List<ProtocolRagChunk> chunks,
        string ownerKind,
        string ownerId,
        string rangeLabel,
        string chunkKind,
        string path,
        IEnumerable<string> cases,
        string[] categories,
        string[] hints)
    {
        var allCases = cases.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        for (var offset = 0; offset < allCases.Length; offset += _options.CaseBatchSize)
        {
            var batch = allCases.Skip(offset).Take(_options.CaseBatchSize).ToArray();
            chunks.Add(MakeChunk(
                ownerKind,
                ownerId,
                chunkKind,
                $"{path}/cases-{offset / _options.CaseBatchSize + 1}",
                rangeLabel,
                [],
                [],
                [.. categories, "case-batch"],
                hints,
                $"cases: {string.Join(", ", batch)}"));
        }
    }

    private ProtocolRagChunk MakeChunk(
        string ownerKind,
        string ownerId,
        string chunkKind,
        string path,
        string versionRange,
        IEnumerable<string> fields,
        IEnumerable<string> kinds,
        IEnumerable<string> categories,
        IEnumerable<string> semanticHints,
        string body)
    {
        var fieldList = SortedUnique(fields);
        var kindList = SortedUnique(kinds);
        var categoryList = SortedUnique(categories);
        var hintList = StableUnique(semanticHints);
        var normalizedBody = CompactText(body, _options.MaxBodyChars);

        var text = string.Join("\n", [
            $"{OwnerHeader}{ownerKind}:{ownerId}",
            $"{ChunkHeader}{chunkKind}",
            $"{PathHeader}{path}",
            $"{VersionRangeHeader}{versionRange}",
            $"fields: {CompactList(fieldList)}",
            $"kinds: {CompactList(kindList)}",
            $"categories: {CompactList(categoryList)}",
            $"semantic hints: {CompactList(hintList)}",
            normalizedBody
        ]);
        text = text.Length <= _options.MaxTextChars ? text : CompactText(text, _options.MaxTextChars);

        var id = $"{ownerKind}:{ownerId}#{path}";
        var hash = ContentHash(ownerKind, ownerId, chunkKind, path, versionRange, CompactText(body, int.MaxValue));
        return new ProtocolRagChunk(
            Id: id,
            OwnerKind: ownerKind,
            OwnerId: ownerId,
            ChunkKind: chunkKind,
            Path: path,
            VersionRange: versionRange,
            Text: text,
            Fields: fieldList,
            Kinds: kindList,
            Categories: categoryList,
            SemanticHints: hintList,
            TextCharCount: text.Length,
            EstimatedTokenCount: EstimateTokens(text),
            ContentHash: hash);
    }

    private static string ContentHash(
        string ownerKind,
        string ownerId,
        string chunkKind,
        string path,
        string versionRange,
        string body)
    {
        var canonical = string.Join("\n", [
            ContentHashFormatVersion,
            $"{OwnerHeader}{ownerKind}:{ownerId}",
            $"{ChunkHeader}{chunkKind}",
            $"{PathHeader}{path}",
            $"{VersionRangeHeader}{versionRange}",
            body
        ]);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static bool ShouldEmitNode(ProtodefType type, string path)
    {
        if (path.EndsWith("/type", StringComparison.Ordinal)) return true;
        var kind = ProtodefTypeFacts.KindName(type);
        return ProtodefTypeFacts.IsShape(kind);
    }

    private static string ChunkKind(string kind) => kind switch
    {
        "cus_switch" => "switch",
        _ => kind
    };

    private string CompactList(IEnumerable<string> values)
    {
        var clean = StableUnique(values.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (clean.Length <= _options.MaxListItems) return string.Join(", ", clean);
        return string.Join(", ", clean.Take(_options.MaxListItems)) + $", ... +{clean.Length - _options.MaxListItems}";
    }

    private static string CompactText(string value, int maxChars)
    {
        value = Whitespace().Replace(value, " ").Trim();

        if (maxChars <= 0) return string.Empty;
        if (value.Length <= maxChars) return value;

        const string suffix = " ... [truncated]";
        if (maxChars <= suffix.Length) return value[..maxChars];

        return value[..(maxChars - suffix.Length)].TrimEnd() + suffix;
    }

    private static int EstimateTokens(string text) => (text.Length + 2) / 3;

    private static string DescribeType(ProtodefType type)
    {
        var kind = ProtodefTypeFacts.KindName(type);
        return type switch
        {
            ProtodefContainer container =>
                $"container fields={string.Join(", ", container.Fields.OrderBy(f => f.Name ?? "", StringComparer.Ordinal).Select(f => $"{f.Name}:{ProtodefTypeFacts.KindName(f.Type)}"))}",
            ProtodefSwitch sw =>
                $"switch compareTo={sw.CompareTo} cases={DescribeCases(sw.Fields?.Keys)} default={sw.Default is not null}",
            ProtodefMapper mapper =>
                $"mapper type={ProtodefTypeFacts.KindName(mapper.Type)} cases={DescribeCases(mapper.Mappings.Select(kv => $"{kv.Key}->{kv.Value}"))}",
            ProtodefArray array =>
                $"array countType={DescribeNullable(array.CountType)} count={array.Count} item={ProtodefTypeFacts.KindName(array.Type)}",
            ProtodefOption option =>
                $"option type={ProtodefTypeFacts.KindName(option.Type)}",
            ProtodefBuffer buffer =>
                $"buffer countType={DescribeNullable(buffer.CountType)} count={buffer.Count} rest={buffer.Rest}",
            ProtodefBitField bitField =>
                $"bitfield fields={string.Join(", ", bitField.Select(x => $"{x.Name}:{x.Size}:{(x.Signed ? "signed" : "unsigned")}"))}",
            ProtodefLoop loop =>
                $"loop endVal={loop.EndValue} type={ProtodefTypeFacts.KindName(loop.Type)}",
            _ => kind
        };
    }

    private static string DescribeCases(IEnumerable<string>? cases)
    {
        if (cases is null) return "";
        var values = cases.OrderBy(x => x, StringComparer.Ordinal).Take(32).ToArray();
        return string.Join(", ", values);
    }

    private static string DescribeNullable(ProtodefType? type) =>
        type is null ? "null" : ProtodefTypeFacts.KindName(type);

    private static IEnumerable<string> CollectKinds(ProtodefType type)
    {
        yield return ProtodefTypeFacts.KindName(type);
        foreach (var (_, child) in type.Children)
        foreach (var kind in CollectKinds(child))
            yield return kind;
    }

    private static string[] ClassifyCategories(
        IReadOnlyDictionary<ProtocolRange, ProtodefType?> history,
        string[] fields,
        string[] kinds)
    {
        var categories = new List<string>();
        if (fields.Length <= 2 && !kinds.Any(ProtodefTypeFacts.IsShape))
            categories.Add("flat");
        else
            categories.Add("nested");

        if (history.Count > 1 || history.Any(x => x.Value is null))
            categories.Add("version-gated");

        foreach (var kind in kinds.Where(ProtodefTypeFacts.IsShape).Distinct(StringComparer.Ordinal))
            categories.Add($"has-{kind}");

        if (kinds.Any(kind => kind.Contains("nbt", StringComparison.OrdinalIgnoreCase)))
            categories.Add("has-nbt");
        if (kinds.Any(kind => kind.Contains("slot", StringComparison.OrdinalIgnoreCase)))
            categories.Add("has-slot");

        return [.. categories];
    }

    private static string[] ClassifySemantic(string ownerId, string[] fields, string[] kinds)
    {
        var fieldSet = fields.Select(x => x.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        var haystack = string.Join(" ", [ownerId, .. fields, .. kinds]).ToLowerInvariant();
        var hints = new List<string>();

        var isResourcePack = ownerId.Contains("resource_pack", StringComparison.OrdinalIgnoreCase) ||
                             (fieldSet.Contains("url") && fieldSet.Contains("hash"));
        if (isResourcePack)
            hints.Add("resource-pack");
        if (ownerId.Contains("chat", StringComparison.OrdinalIgnoreCase) || haystack.Contains("signature"))
            hints.Add("chat");
        if (ContainsAny(haystack, "window", "slot", "inventory", "carrieditem", "clickeditem", "changedslots"))
            hints.Add("inventory");
        if (ContainsAny(haystack, "respawn", "dimension", "biome", "registry", "death", "portal"))
            hints.Add("world");
        if (ContainsAny(haystack, "team", "scoreboard", "collision", "nametag"))
            hints.Add("team");
        if (ContainsAny(haystack, "entity", "player"))
            hints.Add("entity");

        return StableUnique(hints);
    }

    private static bool ContainsAny(string value, params string[] needles) =>
        needles.Any(value.Contains);

    private static string[] SortedUnique(IEnumerable<string> values) =>
        values.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    private static string[] StableUnique(IEnumerable<string> values) =>
        values.Distinct(StringComparer.Ordinal).ToArray();

    private static ProtocolRagOwnerKind ParseOwnerKind(string kind)
    {
        if (kind is not null && OwnerKinds.TryGetValue(kind, out var parsed))
            return parsed;

        throw new ArgumentException($"Unknown chunk kind '{kind}'. Valid values: all, packet, type.", nameof(kind));
    }

    private static bool MatchesFilter(string value, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        var tokens = filter.Split(FilterTokenSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tokens.All(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static string EscapePathPart(string value) =>
        value.Replace("/", "~1", StringComparison.Ordinal).Replace("#", "~0", StringComparison.Ordinal);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
