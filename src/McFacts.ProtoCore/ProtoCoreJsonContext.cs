using System.Text.Json.Serialization;

namespace ProtoCore;

[JsonSerializable(typeof(VersionFile))]
internal sealed partial class ProtoCoreJsonContext : JsonSerializerContext;
