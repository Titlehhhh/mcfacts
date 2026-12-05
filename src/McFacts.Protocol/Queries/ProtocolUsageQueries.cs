using System;
using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using MinecraftData;
using Protodef;

namespace McFacts.Protocol.Queries;

public sealed class ProtocolUsageQueries
{
    private const int UnknownKindOrder = 9;

    private readonly IProtocolRepository _repository;
    private readonly HashSet<string> _nativeTypes;
    private readonly KnownTypeResolver _knownTypes;
    private readonly TypeLookup _typeLookup;
    private readonly Lazy<UsageOwner[]> _owners;

    public ProtocolUsageQueries(IProtocolRepository repository)
    {
        _repository = repository;
        _nativeTypes = repository.GetNativeTypes().ToHashSet(StringComparer.Ordinal);
        _knownTypes = new KnownTypeResolver(repository.GetTypes());
        _typeLookup = new TypeLookup(repository.GetTypes());
        _owners = new Lazy<UsageOwner[]>(BuildOwners, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public UsageSummary[] GetUsage(int? top = null, string? targetKind = null)
    {
        IEnumerable<UsageSummary> summaries = GetUsageRecords()
            .Where(record => MatchesKind(record.TargetKind, targetKind))
            .GroupBy(record => record.TargetId, StringComparer.Ordinal)
            .Select(SummarizeUsage)
            .OrderByDescending(summary => summary.UsageCount)
            .ThenBy(summary => summary.TargetKind, StringComparer.Ordinal)
            .ThenBy(summary => summary.TargetId, StringComparer.Ordinal);

        if (top is > 0)
            summaries = summaries.Take(top.Value);

        return summaries.ToArray();
    }

    private static UsageSummary SummarizeUsage(IGrouping<string, UsageRecord> group)
    {
        var first = group.First();
        return new UsageSummary(
            TargetId: first.TargetId,
            TargetKind: first.TargetKind,
            Label: first.TargetLabel,
            Path: first.TargetPath,
            UsageCount: group.Count(),
            OwnerCount: group.Select(record => record.OwnerId).Distinct(StringComparer.Ordinal).Count(),
            VersionRanges: group.Select(record => record.VersionRange).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray());
    }

    public UsageRecord[] GetUsers(string id)
    {
        var normalized = NormalizeLookupId(id);
        if (!IsKnownTarget(normalized))
            throw new ProtocolNotFoundException(
                $"No packet, type, shape or native value found with id {id}");

        return GetUsageRecords()
            .Where(record => string.Equals(record.TargetId, normalized, StringComparison.Ordinal))
            .OrderBy(record => record.OwnerKind, StringComparer.Ordinal)
            .ThenBy(record => record.OwnerId, StringComparer.Ordinal)
            .ThenBy(record => record.VersionRange, StringComparer.Ordinal)
            .ThenBy(record => record.FieldPath, StringComparer.Ordinal)
            .ToArray();
    }

    public DependencyResult GetDependencies(string id)
    {
        var normalized = NormalizeOwnerId(id);
        var owner = GetOwners().FirstOrDefault(candidate => string.Equals(candidate.Id, normalized, StringComparison.Ordinal));
        if (owner is null)
            throw new ProtocolNotFoundException($"No packet or type found with id {id}");

        var dependencies = GetUsageRecords()
            .Where(record => string.Equals(record.OwnerId, owner.Id, StringComparison.Ordinal))
            .GroupBy(record => record.TargetId, StringComparer.Ordinal)
            .Select(SummarizeDependency)
            .OrderBy(summary => KindOrder(summary.TargetKind))
            .ThenBy(summary => summary.TargetId, StringComparer.Ordinal)
            .ToArray();

        return new DependencyResult(owner.Id, owner.Kind.UsageKind(), owner.Path, dependencies);
    }

    private static DependencySummary SummarizeDependency(IGrouping<string, UsageRecord> group)
    {
        var first = group.First();
        return new DependencySummary(
            TargetId: first.TargetId,
            TargetKind: first.TargetKind,
            Label: first.TargetLabel,
            Path: first.TargetPath,
            UsageCount: group.Count(),
            VersionRanges: group.Select(record => record.VersionRange).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray(),
            FieldPaths: group.Select(record => record.FieldPath).Where(path => path is not null).Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal).ToArray()!);
    }

    public IReadOnlyList<TypeDependency> GetTypeDependencies()
    {
        var typeIds = _repository.GetTypes().Select(TypeId).ToHashSet(StringComparer.Ordinal);
        var deps = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var selfRecursive = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var id in typeIds)
        {
            deps[id] = new HashSet<string>(StringComparer.Ordinal);
            selfRecursive[id] = false;
        }

        var typeKind = ProtocolNodeKind.NamedType.UsageKind();
        foreach (var record in GetUsageRecords())
        {
            if (!string.Equals(record.OwnerKind, typeKind, StringComparison.Ordinal)) continue;
            if (!string.Equals(record.TargetKind, typeKind, StringComparison.Ordinal)) continue;
            if (!typeIds.Contains(record.OwnerId) || !typeIds.Contains(record.TargetId)) continue;

            if (string.Equals(record.OwnerId, record.TargetId, StringComparison.Ordinal))
                selfRecursive[record.OwnerId] = true;
            else
                deps[record.OwnerId].Add(record.TargetId);
        }

        return typeIds
            .OrderBy(id => id, StringComparer.Ordinal)
            .Select(id => new TypeDependency(
                Name: StripTypePrefix(id),
                Deps: deps[id].Select(StripTypePrefix).OrderBy(name => name, StringComparer.Ordinal).ToArray(),
                SelfRecursive: selfRecursive[id]))
            .ToArray();
    }

    private static string StripTypePrefix(string id) =>
        id.StartsWith(ProtocolIdPrefixes.Type, StringComparison.Ordinal) ? id[ProtocolIdPrefixes.Type.Length..] : id;

    private UsageRecord[] GetUsageRecords()
    {
        var records = new List<UsageRecord>();

        foreach (var owner in GetOwners())
            foreach (var (range, type) in owner.History)
            {
                if (type is null) continue;
                AddOwnerRangeRecords(records, owner, range, type);
            }

        return records
            .OrderBy(record => record.OwnerId, StringComparer.Ordinal)
            .ThenBy(record => record.TargetId, StringComparer.Ordinal)
            .ThenBy(record => record.VersionRange, StringComparer.Ordinal)
            .ThenBy(record => record.FieldPath, StringComparer.Ordinal)
            .ToArray();
    }

    private void AddOwnerRangeRecords(
        List<UsageRecord> records,
        UsageOwner owner,
        ProtocolRange range,
        ProtodefType type)
    {
        var rangeLabel = ProtodefTypeFacts.RangeLabel(range);
        var sourcePath = string.IsNullOrWhiteSpace(type.Path) ? owner.Path : type.Path;

        if (owner.Kind == ProtocolNodeKind.Packet)
        {
            var packetNamespace = PacketNamespaceFromId(owner.Id);
            var packetName = PacketNameFromId(owner.Id);
            records.Add(new UsageRecord(
                OwnerId: RegistryId(packetNamespace),
                OwnerKind: ProtocolNodeKind.Registry.UsageKind(),
                OwnerPath: packetNamespace,
                SourcePath: packetNamespace,
                TargetId: owner.Id,
                TargetKind: ProtocolNodeKind.Packet.UsageKind(),
                TargetPath: sourcePath,
                TargetLabel: packetName,
                VersionRange: rangeLabel,
                FieldPath: packetName,
                Case: null));
        }

        Scan(owner, type.CreatePrimitiveResolvedCopy(), rangeLabel, sourcePath, "", records);
    }

    private UsageOwner[] GetOwners() => _owners.Value;

    private UsageOwner[] BuildOwners()
    {
        var owners = new List<UsageOwner>();

        foreach (var (packetNamespace, packets) in _repository.GetPackets().OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            foreach (var (packetName, packet) in packets.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                var id = PacketId(packetNamespace, packetName);
                var path = FirstPath(packet.History) ?? id;
                owners.Add(new UsageOwner(id, ProtocolNodeKind.Packet, path, packet.History));
            }
        }

        foreach (var typeId in _repository.GetTypes().OrderBy(id => id, StringComparer.Ordinal))
        {
            var type = _repository.GetTypeHistory(typeId);
            var path = FirstPath(type.History) ?? type.Id;
            owners.Add(new UsageOwner(TypeId(typeId), ProtocolNodeKind.NamedType, path, type.History));
        }

        return owners.ToArray();
    }

    private void Scan(
        UsageOwner owner,
        ProtodefType type,
        string range,
        string sourcePath,
        string fieldPath,
        List<UsageRecord> records)
    {
        ProtodefTypeFacts.VisitAll(type, fieldPath, ProtodefTypeFacts.DottedChildPath, (node, path, _, switchCase) =>
        {
            var target = ClassifyTarget(ProtodefTypeFacts.KindName(node));

            records.Add(new UsageRecord(
                OwnerId: owner.Id,
                OwnerKind: owner.Kind.UsageKind(),
                OwnerPath: owner.Path,
                SourcePath: sourcePath,
                TargetId: target.Id,
                TargetKind: target.Kind.UsageKind(),
                TargetPath: target.Path,
                TargetLabel: target.Label,
                VersionRange: range,
                FieldPath: ProtodefTypeFacts.EmptyToNull(path),
                Case: switchCase));
        });
    }

    private UsageTarget ClassifyTarget(string kindName)
    {
        if (ProtodefTypeFacts.IsShape(kindName))
            return new UsageTarget(ShapeId(kindName), ProtocolNodeKind.Shape, kindName, kindName);

        if (ProtodefTypeFacts.IsPrimitive(kindName) || _nativeTypes.Contains(kindName))
            return new UsageTarget(NativeId(kindName), ProtocolNodeKind.NativeType, kindName, kindName);

        var resolvedName = _knownTypes.Resolve(kindName);
        return new UsageTarget(TypeId(resolvedName), ProtocolNodeKind.NamedType, resolvedName, ProtodefTypeFacts.ShortTypeName(resolvedName));
    }

    private string NormalizeLookupId(string id)
    {
        if (id.StartsWith(ProtocolIdPrefixes.Packet, StringComparison.Ordinal) ||
            id.StartsWith(ProtocolIdPrefixes.Native, StringComparison.Ordinal) ||
            id.StartsWith(ProtocolIdPrefixes.Shape, StringComparison.Ordinal))
            return id;

        var name = TypeLookup.StripPrefix(id);

        if (ProtodefTypeFacts.IsShape(name))
            return ShapeId(name);

        if (ProtodefTypeFacts.IsPrimitive(name) || _nativeTypes.Contains(name))
            return NativeId(name);

        if (LooksLikePacketId(name) && _repository.ContainsPacket(name))
            return PacketId(name);

        return TypeId(ResolveTypeName(name));
    }

    private string NormalizeOwnerId(string id)
    {
        if (id.StartsWith(ProtocolIdPrefixes.Packet, StringComparison.Ordinal))
            return id;

        var name = TypeLookup.StripPrefix(id);

        if (LooksLikePacketId(name) && _repository.ContainsPacket(name))
            return PacketId(name);

        return TypeId(ResolveTypeName(name));
    }

    private string ResolveTypeName(string name)
    {
        var direct = _typeLookup.Resolve(name);
        return string.Equals(direct, name, StringComparison.Ordinal)
            ? _knownTypes.Resolve(name)
            : direct;
    }

    private bool IsKnownTarget(string normalized)
    {
        if (normalized.StartsWith(ProtocolIdPrefixes.Native, StringComparison.Ordinal))
        {
            var name = normalized[ProtocolIdPrefixes.Native.Length..];
            return ProtodefTypeFacts.IsPrimitive(name) || _nativeTypes.Contains(name);
        }

        if (normalized.StartsWith(ProtocolIdPrefixes.Shape, StringComparison.Ordinal))
            return ProtodefTypeFacts.IsShape(normalized[ProtocolIdPrefixes.Shape.Length..]);

        return GetOwners().Any(owner => string.Equals(owner.Id, normalized, StringComparison.Ordinal));
    }

    private static string? FirstPath(IReadOnlyDictionary<ProtocolRange, ProtodefType?> history) =>
        history.Values.FirstOrDefault(type => type is not null)?.Path;

    private static bool MatchesKind(string value, string? targetKind) =>
        string.IsNullOrWhiteSpace(targetKind) || string.Equals(value, targetKind, StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikePacketId(string id) => id.Count(ch => ch == '.') == 2;

    private static int KindOrder(string kind) => kind switch
    {
        ProtocolNodeKindExtensions.PacketKind => 0,
        ProtocolNodeKindExtensions.NamedTypeUsageKind => 0,
        ProtocolNodeKindExtensions.ShapeKind => 1,
        ProtocolNodeKindExtensions.NativeTypeUsageKind => 2,
        _ => UnknownKindOrder
    };

    private static string RegistryId(string packetNamespace) => $"{ProtocolIdPrefixes.Registry}{packetNamespace}";
    private static string PacketId(string id) => $"{ProtocolIdPrefixes.Packet}{id}";
    private static string PacketId(string packetNamespace, string packetName) => $"{ProtocolIdPrefixes.Packet}{packetNamespace}.{packetName}";
    private static string PacketNamespaceFromId(string id) => string.Join('.', id[ProtocolIdPrefixes.Packet.Length..].Split('.').Take(2));
    private static string PacketNameFromId(string id) => id[(id.LastIndexOf('.') + 1)..];
    private static string TypeId(string typeName) => $"{ProtocolIdPrefixes.Type}{typeName}";
    private static string NativeId(string typeName) => $"{ProtocolIdPrefixes.Native}{typeName}";
    private static string ShapeId(string kindName) => $"{ProtocolIdPrefixes.Shape}{kindName}";

    private sealed record UsageOwner(
        string Id,
        ProtocolNodeKind Kind,
        string Path,
        IReadOnlyDictionary<ProtocolRange, ProtodefType?> History);

    private sealed record UsageTarget(string Id, ProtocolNodeKind Kind, string Path, string Label);
}
