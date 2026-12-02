using System.Text.Json.Serialization;

namespace MinecraftData;

/// <summary>
/// Source-generated metadata for the <c>minecraft-data</c> path catalogue.
/// </summary>
/// <remarks>
/// The loader only needs to read <c>dataPaths.json</c>. Deserializing it through the
/// reflection-based resolver costs a one-off ~35 ms of metadata construction (dynamic IL for
/// every property of <see cref="DataPaths"/> and <see cref="VersionData"/>) on the first call
/// in a process, which is most of the read cost of a short-lived CLI invocation. Generated
/// metadata removes that step and keeps the read trim/AOT-compatible.
/// </remarks>
[JsonSerializable(typeof(DataPaths))]
internal sealed partial class MinecraftDataJsonContext : JsonSerializerContext;
