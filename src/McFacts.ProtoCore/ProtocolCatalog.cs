using System.IO;
using System.Threading;
using MinecraftData;
using Protodef;
using TruePath;

namespace ProtoCore;

/// <summary>
/// The version catalogue of a minecraft-data checkout: every PC protocol number in the
/// requested range, the path of its protocol.json, and the Minecraft releases that speak it.
/// Once the protocol files are parsed they are attached here too, so the catalogue is also the
/// loaded model a repository is built from.
/// </summary>
/// <remarks>
/// Built from <c>dataPaths.json</c> and the per-version <c>version.json</c> files only; no
/// <c>protocol.json</c> is read. Commands that need just the version list use this instead of
/// a fully loaded model.
/// </remarks>
public sealed class ProtocolCatalog
{
    /// <summary>Protocol number → catalogue entry, ordered by protocol number.</summary>
    public SortedDictionary<int, ProtocolInfo> Protocols { get; } = new();

    /// <summary>Minecraft release name → protocol number.</summary>
    public SortedDictionary<string, int> VersionToProtocol { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads <c>dataPaths.json</c> and the per-version <c>version.json</c> files, keeping the
    /// entries whose protocol number falls in <paramref name="minVersion"/>..
    /// <paramref name="maxVersion"/>. The one path both the protocol loader and the entity-type
    /// loader take into the checkout.
    /// </summary>
    public static ProtocolCatalog Create(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dataPaths = DataPathsHelper.ReadDataPaths(dataRoot);
        var catalog = new ProtocolCatalog();

        foreach (var item in dataPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var protocolPath = dataRoot.DataPath / item.Value.Protocol / "protocol.json";
            var versionPath = dataRoot.DataPath / item.Value.Version / "version.json";

            var versionFile = VersionFile.Read(versionPath);
            if (versionFile.Version >= minVersion && versionFile.Version <= maxVersion)
                catalog.Add(versionFile, protocolPath, item.Value.Entities);
        }

        return catalog;
    }

    /// <summary>
    /// Attaches an already parsed <c>protocol.json</c> to a catalogue entry. Parsing is a separate
    /// step so a caller can first look for a precomputed model and skip it.
    /// </summary>
    public void AttachParsedProtocol(ProtocolInfo entry, ProtodefProtocol protocol) =>
        entry.Protocol = protocol;

    internal void Add(VersionFile file, AbsolutePath protocolPath, string? entitySource = null)
    {
        int version = file.Version;
        string minecraftVersion = file.MinecraftVersion!;

        if (Protocols.TryGetValue(version, out var protocolInfo))
        {
            protocolInfo.MinecraftVersions.Add(minecraftVersion);
        }
        else
        {
            protocolInfo = new ProtocolInfo(version, protocolPath, null, [minecraftVersion]);
            Protocols.Add(version, protocolInfo);
        }

        if (!string.IsNullOrEmpty(entitySource))
        {
            protocolInfo.EntitySources.Add(entitySource);
            protocolInfo.EntityMinecraftVersions.Add(minecraftVersion);
        }

        VersionToProtocol.TryAdd(minecraftVersion, version);
    }
}
