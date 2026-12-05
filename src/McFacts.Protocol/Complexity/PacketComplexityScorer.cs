using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Comparers;
using Protodef.Enumerable;

namespace McFacts.Protocol.Complexity;

public static class PacketComplexityScorer
{
    private const int RangeWeight = 10;
    private const int FieldWeight = 2;
    private const int ArrayWeight = 15;
    private const int NestedArrayWeight = 20;
    private const int MapperWeight = 5;
    private const int SwitchWeight = 15;
    private const int OptionWeight = 10;
    private const int TypeConflictWeight = 15;

    public static int Compute(IReadOnlyDictionary<ProtocolRange, ProtodefType?> history)
    {
        var nonNull = history.Where(kv => kv.Value is not null).ToList();
        if (nonNull.Count == 0) return 0;

        int score = 0;

        score += nonNull.Count * RangeWeight;

        var maxFields = nonNull
            .Select(kv => CountFields(kv.Value!))
            .DefaultIfEmpty(0).Max();
        score += maxFields * FieldWeight;

        var hasMapper = false;
        var hasSwitch = false;
        var hasOption = false;
        var hasArray = false;
        var hasNestedArray = false;
        foreach (var (_, type) in nonNull)
        {
            hasMapper      |= HasType<ProtodefMapper>(type!);
            hasSwitch      |= HasType<ProtodefSwitch>(type!);
            hasOption      |= HasType<ProtodefOption>(type!);
            hasArray       |= HasType<ProtodefArray>(type!);
            hasNestedArray |= HasNestedArray(type!);
        }

        if (hasArray)       score += ArrayWeight;
        if (hasNestedArray) score += NestedArrayWeight;
        if (hasMapper)      score += MapperWeight;
        if (hasSwitch)      score += SwitchWeight;
        if (hasOption)      score += OptionWeight;

        score += CountTypeConflicts(nonNull) * TypeConflictWeight;

        return score;
    }

    private static int CountFields(ProtodefType type) => type switch
    {
        ProtodefContainer container => container.Fields.Sum(CountField),
        ProtodefSwitch sw => sw.Children.Sum(child => CountFields(child.Value)),
        _ => 0
    };

    private static int CountField(ProtodefContainerField field) =>
        (field.IsAnon ? 0 : 1) + CountFields(field.Type);

    private static bool HasType<T>(ProtodefType type) where T : ProtodefType
    {
        if (type is T) return true;
        foreach (var (_, child) in type.Children)
            if (HasType<T>(child)) return true;
        return false;
    }

    private static bool HasNestedArray(ProtodefType type)
    {
        if (type is ProtodefArray)
        {
            foreach (var (_, child) in type.Children)
                if (child is ProtodefArray) return true;
        }
        foreach (var (_, child) in type.Children)
            if (HasNestedArray(child)) return true;
        return false;
    }

    private static int CountTypeConflicts(List<KeyValuePair<ProtocolRange, ProtodefType?>> ranges)
    {
        if (ranges.Count < 2) return 0;

        var fieldMaps = ranges
            .Select(kv => kv.Value is not null
                ? ExtractNamedFields(kv.Value)
                : new Dictionary<string, ProtodefType>())
            .ToList();

        return fieldMaps
            .SelectMany(d => d.Keys)
            .Distinct()
            .Count(name =>
            {
                var types = fieldMaps
                    .Where(d => d.ContainsKey(name))
                    .Select(d => d[name])
                    .ToList();
                return types.Count > 1
                       && types.Any(t => !ProtodefTypeStructuralComparer.Instance.Equals(t, types[0]));
            });
    }

    private static Dictionary<string, ProtodefType> ExtractNamedFields(ProtodefType type)
    {
        var result = new Dictionary<string, ProtodefType>();
        ExtractNamedFieldsInto(type, result);
        return result;
    }

    private static void ExtractNamedFieldsInto(ProtodefType type, Dictionary<string, ProtodefType> result)
    {
        if (type is ProtodefContainer container)
        {
            foreach (var field in container.Fields)
            {
                if (field.IsAnon)
                    ExtractNamedFieldsInto(field.Type, result);
                else
                    result[field.Name!] = field.Type;
            }
        }
        else if (type is ProtodefSwitch sw)
        {
            foreach (var (_, caseType) in sw.Children)
                ExtractNamedFieldsInto(caseType, result);
        }
    }
}

