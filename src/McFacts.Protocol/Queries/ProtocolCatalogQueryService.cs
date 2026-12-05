using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Repository;
using ProtoCore;

namespace McFacts.Protocol.Queries;

public sealed class ProtocolCatalogQueryService
{
    private readonly ProtocolCatalog _catalog;
    private readonly ProtocolRange _supported;

    public ProtocolCatalogQueryService(ProtocolCatalog catalog, ProtocolRange supported)
    {
        _catalog = catalog;
        _supported = supported;
    }

    public ProtocolVersionsResult GetVersions()
    {
        var versions = _catalog.Protocols.Select(
            kv => new ProtocolVersionEntry(kv.Key, kv.Value.MinecraftVersions.ToArray()));

        return BuildVersions(versions, ActualRange());
    }

    private ProtocolRange ActualRange()
    {
        if (_catalog.Protocols.Count == 0)
            return _supported;

        return new ProtocolRange(_catalog.Protocols.Keys.Min(), _catalog.Protocols.Keys.Max());
    }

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
