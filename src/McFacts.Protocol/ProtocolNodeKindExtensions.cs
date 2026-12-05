namespace McFacts.Protocol;

public static class ProtocolNodeKindExtensions
{
    public const string PacketKind = "packet";
    public const string ShapeKind = "shape";
    public const string RegistryKind = "registry";
    public const string UnknownKind = "unknown";
    public const string NamedTypeUsageKind = "type";
    public const string NativeTypeUsageKind = "native";
    public const string NamedTypeGraphKind = "namedType";
    public const string NativeTypeGraphKind = "nativeType";

    public static string GraphKind(this ProtocolNodeKind kind) => kind switch
    {
        ProtocolNodeKind.Packet => PacketKind,
        ProtocolNodeKind.NamedType => NamedTypeGraphKind,
        ProtocolNodeKind.Shape => ShapeKind,
        ProtocolNodeKind.NativeType => NativeTypeGraphKind,
        ProtocolNodeKind.Registry => RegistryKind,
        _ => UnknownKind
    };

    public static string UsageKind(this ProtocolNodeKind kind) => kind switch
    {
        ProtocolNodeKind.Packet => PacketKind,
        ProtocolNodeKind.NamedType => NamedTypeUsageKind,
        ProtocolNodeKind.Shape => ShapeKind,
        ProtocolNodeKind.NativeType => NativeTypeUsageKind,
        ProtocolNodeKind.Registry => RegistryKind,
        _ => UnknownKind
    };

    public static string EdgeKind(this ProtocolNodeKind kind) =>
        kind == ProtocolNodeKind.Shape ? "containsShape" : "usesType";
}
