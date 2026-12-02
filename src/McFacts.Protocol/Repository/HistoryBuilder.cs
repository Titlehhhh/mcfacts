using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Humanizer;
using ProtoCore;
using Protodef;

namespace McFacts.Protocol.Repository;

public static class HistoryBuilder
{
    /// <summary>
    /// Returns a lazily populated view over the type histories. No history is built here;
    /// each type is resolved (and cached for the process lifetime) on its first access.
    /// The key is the type path, or the merged path when several paths differ only by case
    /// (mirrors the previous eager deduplication).
    /// </summary>
    public static IReadOnlyDictionary<string, TypeHistory> Build(ProtocolMap map)
    {
        return new LazyTypeHistories(map);
    }

    /// <summary>
    /// <see cref="IReadOnlyDictionary{TKey,TValue}"/> that builds one <see cref="TypeHistory"/>
    /// per entry on first access and memoises it. Enumerating keys/values builds every entry
    /// (callers such as <c>types</c>, <c>stats</c> and <c>graph</c> need the whole set), while
    /// the indexer and <see cref="TryGetValue"/> touch a single group.
    /// </summary>
    private sealed class LazyTypeHistories : IReadOnlyDictionary<string, TypeHistory>
    {
        private readonly ProtocolMap _map;
        private readonly Lazy<Dictionary<string, string[]>> _groups;
        private readonly ConcurrentDictionary<string, Lazy<TypeHistory>> _cache =
            new(StringComparer.Ordinal);

        public LazyTypeHistories(ProtocolMap map)
        {
            _map = map;
            _groups = new Lazy<Dictionary<string, string[]>>(
                () => BuildGroups(map),
                LazyThreadSafetyMode.ExecutionAndPublication);
        }

        private static Dictionary<string, string[]> BuildGroups(ProtocolMap map)
        {
            // Same collection and order the eager Build used (GetAllTypes returns a
            // case-sensitive HashSet snapshot), grouped case-insensitively like RemoveDuplicates.
            var grouped = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();

            foreach (var path in GetAllTypes(map))
            {
                if (!grouped.TryGetValue(path, out var paths))
                {
                    grouped[path] = paths = new List<string>();
                    order.Add(path);
                }

                paths.Add(path);
            }

            var groups = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var first in order)
            {
                var paths = grouped[first];
                // MergeTypeHistories leaves a single history untouched and otherwise replaces
                // the id with a Pascalized copy of the first path.
                var key = paths.Count == 1 ? paths[0] : paths[0].Pascalize();
                groups.Add(key, paths.ToArray());
            }

            return groups;
        }

        private TypeHistory BuildGroup(string key)
        {
            var paths = _groups.Value[key];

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

        public TypeHistory this[string key] => Get(key);

        public IEnumerable<string> Keys => _groups.Value.Keys;

        public IEnumerable<TypeHistory> Values => _groups.Value.Keys.Select(Get);

        public int Count => _groups.Value.Count;

        public bool ContainsKey(string key) => _groups.Value.ContainsKey(key);

        public bool TryGetValue(string key, out TypeHistory value)
        {
            if (_groups.Value.ContainsKey(key))
            {
                value = Get(key);
                return true;
            }

            value = null!;
            return false;
        }

        public IEnumerator<KeyValuePair<string, TypeHistory>> GetEnumerator()
        {
            foreach (var key in _groups.Value.Keys)
                yield return new KeyValuePair<string, TypeHistory>(key, Get(key));
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static IEnumerable<TypeHistory> RemoveDuplicates(IEnumerable<TypeHistory> histories)
    {
        return histories
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => MergeTypeHistories(x.ToArray()));
    }

    private static TypeHistory BuildHistory(ProtocolMap map, string path)
    {
        
        var name = NameFromPath(path).Pascalize();
        var resolved = ResolveType(map, path).ToArray();

        if (path.Contains("MovementFlags"))
        {
            var dict = resolved.ToDictionary();
            var v768 = dict[768]!;
            var v769 = dict[769]!;
            
            var gg = v768.Equals(v769);
            //Debugger.Break();
        }
        
        return new TypeHistory
        {
            Id = path,
            Name = name,
            History = CollapseByVersion(resolved, EqualTwoStructure)
        };
    }

    private static Dictionary<int, ProtodefType?> ExpandHistory(
        Dictionary<ProtocolRange, ProtodefType?> history)
    {
        var result = new Dictionary<int, ProtodefType?>();

        foreach (var (range, type) in history)
            for (var v = range.From; v <= range.To; v++)
                result[v] = type;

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
            Id = a.Id.Pascalize(),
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
        return a.Equals(b);
    }

    private static IEnumerable<KeyValuePair<int, ProtodefType?>> ResolveType(
        ProtocolMap map,
        string path)
    {
        return
            from item in map.Protocols
            let type = item.Value.Protocol!.GetByPath(path)
            select new KeyValuePair<int, ProtodefType?>(item.Key, type);
    }

    private static string[] GetAllTypes(ProtocolMap map)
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

    public static string[] GetNativeTypeNames(ProtocolMap map)
    {
        return map.Protocols.Values
            .SelectMany(x =>
                x.Protocol!.EnumerateTypes()
                    .Where(kv => kv.Value.IsCustom("native"))
                    .Select(kv => kv.Value.Path))
            .ToHashSet()
            .Order()
            .ToArray();
    }

    public static string NameFromPath(string path)
    {
        var strings = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (strings.Length > 1) return strings[^1];

        return strings[0];
    }

    private static string PascalizePath(string path)
    {
        var strings = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var last = strings[^1].Pascalize();
        strings[^1] = last;
        return string.Join('.', strings);
    }
}
