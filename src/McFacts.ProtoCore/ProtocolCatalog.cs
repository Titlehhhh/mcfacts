using System.IO;
using System.Threading;
using MinecraftData;
using Protodef;
using TruePath;

namespace ProtoCore;

public sealed class ProtocolCatalog
{
    public SortedDictionary<int, ProtocolInfo> Protocols { get; } = new();

    public SortedDictionary<string, int> VersionToProtocol { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static ProtocolCatalog Create(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dataPaths = dataRoot.DataPaths.ReadDataPaths();
        var catalog = new ProtocolCatalog();

        foreach (var item in dataPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entry = item.Value;
            if (entry.Protocol is null || entry.Version is null)
                throw new ProtocolDataException(
                    $"The dataPaths entry '{item.Key}' has no 'protocol' or 'version'.");

            var protocolPath = dataRoot.DataPath / entry.Protocol / "protocol.json";
            var versionPath = dataRoot.DataPath / entry.Version / "version.json";

            var versionFile = VersionFile.Read(versionPath);
            if (versionFile.Version >= minVersion && versionFile.Version <= maxVersion)
                catalog.Add(versionFile, protocolPath, entry.Entities);
        }

        return catalog;
    }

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
