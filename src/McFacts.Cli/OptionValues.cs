using System;
using System.Collections.Generic;
using McFacts.Protocol;
using McFacts.Protocol.Rag;
using MinecraftData;

namespace McFacts.Cli;

internal static class OptionValues
{
    private static readonly string[] UsageKinds =
    [
        ProtocolNodeKindExtensions.PacketKind,
        ProtocolNodeKindExtensions.NamedTypeUsageKind,
        ProtocolNodeKindExtensions.ShapeKind,
        ProtocolNodeKindExtensions.NativeTypeUsageKind
    ];

    private static readonly string[] ChunkKinds =
    [
        ProtocolRagChunker.AllKind,
        ProtocolRagChunker.PacketKind,
        ProtocolRagChunker.TypeKind
    ];

    internal static string? UsageKind(string? raw) => Kind(raw, UsageKinds);

    internal static string? ChunkKind(string? raw) => Kind(raw, ChunkKinds);

    internal static int? Top(int? raw) => Positive(raw, "--top");

    internal static int? MaxChars(int? raw) => Positive(raw, "--max-chars");

    internal static int? ProtocolVersion(int? raw) => Positive(raw, "--pv");

    private static int? Positive(int? raw, string optionName)
    {
        if (raw is null)
            return null;

        if (raw <= 0)
            throw new InvalidOptionValueException(
                $"Invalid {optionName} value '{raw}'. Expected a positive integer.");

        return raw;
    }

    private static string? Kind(string? raw, IReadOnlyList<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        foreach (var candidate in allowed)
        {
            if (string.Equals(candidate, raw.Trim(), StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        throw new InvalidOptionValueException(
            $"Invalid --kind value '{raw}'. Valid values: {string.Join(", ", allowed)}.");
    }
}
