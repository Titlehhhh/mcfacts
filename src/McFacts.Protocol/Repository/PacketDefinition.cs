using System;
using System.Collections.Generic;
using System.Threading;
using Protodef;
using Protodef.Primitive;

namespace McFacts.Protocol.Repository;

public class PacketDefinition
{
    private readonly string _namespace;
    private readonly IReadOnlyDictionary<string, TypeHistory>? _types;
    private readonly IReadOnlyList<PacketPart> _parts;
    private readonly Lazy<IReadOnlyDictionary<ProtocolRange, ProtodefType?>> _history;

    public PacketDefinition(string ns, string name, TypeHistory history)
    {
        Namespace = ns;
        Name = name;
        _namespace = ns;
        _parts = Array.Empty<PacketPart>();
        PacketIds = Array.Empty<PacketIdEntry>();
        _history = new Lazy<IReadOnlyDictionary<ProtocolRange, ProtodefType?>>(
            () => history.History,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal PacketDefinition(
        string ns,
        string name,
        IReadOnlyDictionary<string, TypeHistory> types,
        IReadOnlyList<PacketPart> parts,
        IReadOnlyList<PacketIdEntry> packetIds)
    {
        Namespace = ns;
        Name = name;
        _namespace = ns;
        _types = types;
        _parts = parts;
        PacketIds = packetIds;
        _history = new Lazy<IReadOnlyDictionary<ProtocolRange, ProtodefType?>>(
            BuildHistory,
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string Namespace { get; init; }
    public string Name { get; init; }

    public IReadOnlyDictionary<ProtocolRange, ProtodefType?> History => _history.Value;

    public IReadOnlyList<PacketIdEntry> PacketIds { get; }

    private IReadOnlyDictionary<ProtocolRange, ProtodefType?> BuildHistory()
    {
        TypeHistory? merged = null;

        foreach (var part in _parts)
        {
            var found = part.CustomTypeName is null
                ? new TypeHistory
                {
                    Name = Name,
                    Id = part.FieldKey,
                    History = new Dictionary<ProtocolRange, ProtodefType?>
                    {
                        { part.Range, new ProtodefVoid() }
                    }
                }
                : ProtocolRepository.FindType(_namespace, part.CustomTypeName, _types!);

            merged = merged is null ? found : HistoryBuilder.MergeTypeHistories(merged, found);
        }

        return merged?.History ?? new Dictionary<ProtocolRange, ProtodefType?>();
    }

    internal readonly record struct PacketPart(ProtocolRange Range, string FieldKey, string? CustomTypeName);
}
