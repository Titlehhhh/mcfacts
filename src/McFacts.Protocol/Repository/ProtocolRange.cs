using System;
using System.Globalization;
using System.Text.Json.Serialization;
using McFacts.Protocol.Converters;

namespace McFacts.Protocol.Repository;

[JsonConverter(typeof(ProtocolRangeJsonConverter))]
public readonly record struct ProtocolRange
{
    public ProtocolRange(int from, int to)
    {
        if (from > to)
            throw new ArgumentException("from > to");

        From = from;
        To = to;
    }

    public int From { get; }
    public int To { get; }

    public override string ToString()
    {
        return From == To
            ? From.ToString(CultureInfo.InvariantCulture)
            : $"{From.ToString(CultureInfo.InvariantCulture)}-{To.ToString(CultureInfo.InvariantCulture)}";
    }

    public bool Contains(int version)
    {
        return version >= From && version <= To;
    }
}

