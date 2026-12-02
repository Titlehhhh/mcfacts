namespace ProtoCore;

/// <summary>
/// The protocols of a version range: the <see cref="ProtocolCatalog"/> entries plus the parsed
/// <c>protocol.json</c> of every entry in it.
/// </summary>
public class ProtocolMap
{
    private readonly ProtocolCatalog _catalog;

    public ProtocolMap() : this(new ProtocolCatalog())
    {
    }

    public ProtocolMap(ProtocolCatalog catalog)
    {
        _catalog = catalog;
    }

    public SortedDictionary<int, ProtocolInfo> Protocols => _catalog.Protocols;

    public SortedDictionary<string, int> VersionToProtocol => _catalog.VersionToProtocol;
}
