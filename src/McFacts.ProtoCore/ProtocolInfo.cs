using Protodef;
using TruePath;

namespace ProtoCore;

public class ProtocolInfo(
    int version,
    AbsolutePath path,
    ProtodefProtocol? protocol,
    SortedSet<string> MinecraftVersions
)
{
    public int Version { get; init; } = version;
    public AbsolutePath Path { get; init; } = path;
    public ProtodefProtocol? Protocol { get; set; } = protocol;
    public SortedSet<string> MinecraftVersions { get; init; } = MinecraftVersions;

    /// <summary>
    /// The <c>entities.json</c> registries the releases of this protocol point at, relative to
    /// <c>data/</c>. Usually one; a protocol shared by several releases can name more than one.
    /// </summary>
    public SortedSet<string> EntitySources { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The releases of this protocol that declare an entity type registry. Only these appear in
    /// the <c>entity-types</c> answer, even when the protocol itself has more releases.
    /// </summary>
    public SortedSet<string> EntityMinecraftVersions { get; } = new(StringComparer.Ordinal);
}
