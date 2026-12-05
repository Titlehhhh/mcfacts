using System.Text.Json.Serialization;

namespace MinecraftData;

[JsonSerializable(typeof(DataPaths))]
internal sealed partial class MinecraftDataJsonContext : JsonSerializerContext;
