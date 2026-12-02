using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using ProtoCore;

namespace McFacts.Protocol.Queries;

/// <summary>
/// Queries answered by the version catalogue alone. Nothing here reads <c>protocol.json</c>,
/// so these commands stay fast regardless of how expensive a full protocol load is.
/// </summary>
public sealed class ProtocolCatalogQueryService
{
    private readonly ProtocolCatalog _catalog;
    private readonly ProtocolRange _supported;

    public ProtocolCatalogQueryService(ProtocolCatalog catalog, ProtocolRange supported)
    {
        _catalog = catalog;
        _supported = supported;
    }

    /// <summary>
    /// Same payload as <see cref="ProtocolQueryService.GetVersions"/>, read from the catalogue.
    /// </summary>
    public ProtocolVersionsResult GetVersions() =>
        BuildVersions(
            _catalog.Protocols.Select(
                kv => new ProtocolVersionEntry(kv.Key, kv.Value.MinecraftVersions.ToArray())),
            _supported);

    /// <summary>
    /// Single place that turns version entries into the <c>versions</c> payload, so the
    /// catalogue path and the full-repository path cannot drift apart.
    /// </summary>
    internal static ProtocolVersionsResult BuildVersions(
        IEnumerable<ProtocolVersionEntry> versions,
        ProtocolRange supported)
    {
        var entries = versions
            .OrderBy(entry => entry.Protocol)
            .Select(entry => new ProtocolVersionEntryResult(
                entry.Protocol,
                entry.Versions.ToArray(),
                string.Join(", ", entry.Versions)))
            .ToArray();

        return new ProtocolVersionsResult(entries.Length, supported.From, supported.To, entries);
    }
}
