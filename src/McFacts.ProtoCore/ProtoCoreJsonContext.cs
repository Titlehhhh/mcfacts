using System.Text.Json.Serialization;

namespace ProtoCore;

/// <summary>
/// Source-generated metadata for the per-version <c>version.json</c> descriptor.
/// </summary>
/// <remarks>
/// The catalogue reads one <c>version.json</c> per data version. The files are tiny, but the
/// reflection-based resolver still builds (and caches) metadata for <see cref="VersionFile"/>
/// on the first read, so the generated accessors avoid paying that in every CLI process and
/// keep the read trim/AOT-compatible.
/// </remarks>
[JsonSerializable(typeof(VersionFile))]
internal sealed partial class ProtoCoreJsonContext : JsonSerializerContext;
