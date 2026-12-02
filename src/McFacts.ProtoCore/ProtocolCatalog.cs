using TruePath;

namespace ProtoCore;

/// <summary>
/// The version catalogue of a minecraft-data checkout: every PC protocol number in the
/// requested range, the path of its protocol.json, and the Minecraft releases that speak it.
/// </summary>
/// <remarks>
/// Built from <c>dataPaths.json</c> and the per-version <c>version.json</c> files only; no
/// <c>protocol.json</c> is read. Commands that need just the version list use this instead of
/// a fully loaded <see cref="ProtocolMap"/>.
/// </remarks>
public sealed class ProtocolCatalog
{
    /// <summary>Protocol number → catalogue entry, ordered by protocol number.</summary>
    public SortedDictionary<int, ProtocolInfo> Protocols { get; } = new();

    /// <summary>Minecraft release name → protocol number.</summary>
    public SortedDictionary<string, int> VersionToProtocol { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal void Add(VersionFile file, AbsolutePath protocolPath)
    {
        int version = file.Version;
        string minecraftVersion = file.MinecraftVersion!;

        if (Protocols.TryGetValue(version, out var protocolInfo))
        {
            protocolInfo.MinecraftVersions.Add(minecraftVersion);
        }
        else
        {
            Protocols.Add(version, new ProtocolInfo(version,
                protocolPath, null, [minecraftVersion]));
        }

        VersionToProtocol.TryAdd(minecraftVersion, version);
    }
}
