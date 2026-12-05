using System;
using System.Linq;
using MinecraftData;

namespace McFacts.Protocol.Queries;

public sealed class RecordFilter
{
    private const char TokenSeparator = '|';

    private static readonly RecordFilter MatchAll = new([], matchesAll: true);

    private readonly string[] _tokens;
    private readonly bool _matchesAll;

    private RecordFilter(string[] tokens, bool matchesAll)
    {
        _tokens = tokens;
        _matchesAll = matchesAll;
    }

    public static RecordFilter Parse(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return MatchAll;

        var tokens = filter.Split(
            TokenSeparator,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0)
            throw new InvalidOptionValueException(
                $"Invalid --filter value '{filter}'. Expected at least one non-empty token between '|' separators.");

        return new RecordFilter(tokens, matchesAll: false);
    }

    public bool Matches(string value) =>
        _matchesAll || _tokens.All(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
}
