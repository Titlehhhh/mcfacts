using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MinecraftData;
using ProtoCore;
using Protodef;
using Protodef.Comparers;

namespace McFacts.Protocol.Repository;

public static class HistoryBuilder
{
    public static IReadOnlyDictionary<string, TypeHistory> Build(ProtocolCatalog map)
    {
        return new LazyTypeHistories(map);
    }

    private sealed class LazyTypeHistories : IReadOnlyDictionary<string, TypeHistory>
    {
        private readonly ProtocolCatalog _map;
        private readonly Lazy<TypeIndex> _index;
        private readonly ConcurrentDictionary<string, Lazy<TypeHistory>> _cache =
            new(StringComparer.Ordinal);

        public LazyTypeHistories(ProtocolCatalog map)
        {
            _map = map;
            _index = new Lazy<TypeIndex>(
                () => BuildIndex(map),
                LazyThreadSafetyMode.ExecutionAndPublication);
        }

        private static TypeIndex BuildIndex(ProtocolCatalog map)
        {
            var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();

            foreach (var path in GetAllTypes(map).Order(StringComparer.Ordinal))
            {
                if (!grouped.TryGetValue(path, out var paths))
                {
                    grouped[path] = paths = new List<string>();
                    order.Add(path);
                }

                paths.Add(path);
            }

            var groups = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var first in order)
            {
                var paths = grouped[first];
                paths.Sort(StringComparer.Ordinal);
                var key = TypeKey.GroupKey(paths[0], paths.Count);
                groups.Add(key, paths.ToArray());

                foreach (var path in paths)
                    aliases[path] = key;

                aliases[key] = key;
            }

            return new TypeIndex(groups, aliases);
        }

        private TypeHistory BuildGroup(string key)
        {
            var paths = _index.Value.Groups[key];

            if (paths.Length == 1)
                return BuildHistory(_map, paths[0]);

            return MergeTypeHistories(paths.Select(path => BuildHistory(_map, path)).ToArray());
        }

        private TypeHistory Get(string key) =>
            _cache.GetOrAdd(
                key,
                static (k, self) => new Lazy<TypeHistory>(
                    () => self.BuildGroup(k),
                    LazyThreadSafetyMode.ExecutionAndPublication),
                this).Value;

        private string Resolve(string key)
        {
            if (_index.Value.Aliases.TryGetValue(key, out var canonical))
                return canonical;

            throw new KeyNotFoundException(key);
        }

        public TypeHistory this[string key] => Get(Resolve(key));

        public IEnumerable<string> Keys => _index.Value.Groups.Keys;

        public IEnumerable<TypeHistory> Values => _index.Value.Groups.Keys.Select(Get);

        public int Count => _index.Value.Groups.Count;

        public bool ContainsKey(string key) => _index.Value.Aliases.ContainsKey(key);

        public bool TryGetValue(string key, out TypeHistory value)
        {
            if (_index.Value.Aliases.TryGetValue(key, out var canonical))
            {
                value = Get(canonical);
                return true;
            }

            value = null!;
            return false;
        }

        public IEnumerator<KeyValuePair<string, TypeHistory>> GetEnumerator()
        {
            foreach (var key in _index.Value.Groups.Keys)
                yield return new KeyValuePair<string, TypeHistory>(key, Get(key));
        }

        private sealed record TypeIndex(
            Dictionary<string, string[]> Groups,
            Dictionary<string, string> Aliases);

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static TypeHistory BuildHistory(ProtocolCatalog map, string path)
    {
        
        var name = NameFromPath(path).Pascalize();
        var resolved = ResolveType(map, path).ToArray();

        return new TypeHistory
        {
            Id = path,
            Name = name,
            History = CollapseByVersion(resolved, EqualTwoStructure)
        };
    }

    private const int MaxVersionSpan = 20_000;

    private static Dictionary<int, ProtodefType?> ExpandHistory(
        IReadOnlyDictionary<ProtocolRange, ProtodefType?> history)
    {
        var result = new Dictionary<int, ProtodefType?>();

        foreach (var (range, type) in history)
        {
            var width = (long)range.To - range.From + 1;

            if (width > MaxVersionSpan)
                throw new ProtocolDataException(
                    $"Protocol range {range} spans {width} versions, exceeding the supported maximum of {MaxVersionSpan}");

            for (var v = range.From; v <= range.To; v++)
                result[v] = type;
        }

        return result;
    }

    public static TypeHistory MergeTypeHistories(TypeHistory[] histories)
    {
        var result = histories[0];
        for (var i = 1; i < histories.Length; i++) result = MergeTypeHistories(result, histories[i]);
        return result;
    }

    public static TypeHistory MergeTypeHistories(
        TypeHistory a,
        TypeHistory b)
    {
        var name = a.Name.Pascalize();

        var va = ExpandHistory(a.History);
        var vb = ExpandHistory(b.History);

        var merged = new SortedDictionary<int, ProtodefType?>();

        foreach (var version in va.Keys.Union(vb.Keys))
        {
            va.TryGetValue(version, out var ta);
            vb.TryGetValue(version, out var tb);

            if (ta is null)
                merged[version] = tb;
            else if (tb is null)
                merged[version] = ta;
            else if (EqualTwoStructure(ta, tb))
                merged[version] = ta;
            else
                throw new InvalidOperationException(
                    $"Type conflict at version {version}");
        }

        var collapsed =
            CollapseByVersion(
                merged,
                EqualTwoStructure
            );

        return new TypeHistory
        {
            Id = TypeKey.Canonicalize(a.Id),
            Name = name,
            History = collapsed
        };
    }

    private static Dictionary<ProtocolRange, T?>
        CollapseByVersion<T>(
            IEnumerable<KeyValuePair<int, T?>> source,
            Func<T?, T?, bool> equals)
    {
        var result = new Dictionary<ProtocolRange, T?>();

        using var e = source.OrderBy(x => x.Key).GetEnumerator();
        if (!e.MoveNext())
            return result;

        var from = e.Current.Key;
        var to = from;
        var current = e.Current.Value;

        while (e.MoveNext())
            if (equals(current, e.Current.Value))
            {
                to = e.Current.Key;
            }
            else
            {
                result.Add(new ProtocolRange(from, to), current);
                from = to = e.Current.Key;
                current = e.Current.Value;
            }

        result.Add(new ProtocolRange(from, to), current);
        return result;
    }


    private static bool EqualTwoStructure(ProtodefType? a, ProtodefType? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        return ProtodefTypeStructuralComparer.Instance.Equals(a, b);
    }

    private static IEnumerable<KeyValuePair<int, ProtodefType?>> ResolveType(
        ProtocolCatalog map,
        string path)
    {
        return
            from item in map.Protocols
            let type = item.Value.Protocol!.GetByPath(path)
            select new KeyValuePair<int, ProtodefType?>(item.Key, type);
    }

    private static string[] GetAllTypes(ProtocolCatalog map)
    {
        return map.Protocols.Values
            .Select(x =>
                x.Protocol!.EnumerateTypes()
                    .Where(y => !y.Value.IsCustom("native"))
                    .Select(y => y.Value.Path))
            .SelectMany(x => x)
            .ToHashSet()
            .ToArray();
    }

    public static string[] GetNativeTypeNames(ProtocolCatalog map)
    {
        return map.Protocols.Values
            .SelectMany(x =>
                x.Protocol!.EnumerateTypes()
                    .Where(kv => kv.Value.IsCustom("native"))
                    .Select(kv => kv.Value.Path))
            .ToHashSet()
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    public static string NameFromPath(string path)
    {
        var strings = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (strings.Length > 1) return strings[^1];

        return strings[0];
    }
}
