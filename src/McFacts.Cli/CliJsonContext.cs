using System.Collections.Generic;
using System.Text.Json.Serialization;
using McFacts.Protocol.Caching;
using McFacts.Protocol.Graph;
using McFacts.Protocol.Loading;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Rag;

namespace McFacts.Cli;

/// <summary>
/// Source-generated metadata for every payload the CLI prints. The CLI no longer resolves
/// serializer metadata through reflection, so each command passes the generated type info for
/// its own result type to <see cref="CommandContext.Write{T}"/>.
/// </summary>
[JsonSerializable(typeof(IReadOnlyDictionary<string, string[]>), TypeInfoPropertyName = "StringArrayMap")]
[JsonSerializable(typeof(string[]), TypeInfoPropertyName = "StringArray")]
[JsonSerializable(typeof(UsageSummary[]), TypeInfoPropertyName = "UsageSummaryArray")]
[JsonSerializable(typeof(UsageRecord[]), TypeInfoPropertyName = "UsageRecordArray")]
[JsonSerializable(typeof(DependencyResult), TypeInfoPropertyName = "DependencyResult")]
[JsonSerializable(typeof(PacketIdsResult), TypeInfoPropertyName = "PacketIdsResult")]
[JsonSerializable(typeof(PacketIdMapResult), TypeInfoPropertyName = "PacketIdMapResult")]
[JsonSerializable(typeof(ProtocolRagChunkSet), TypeInfoPropertyName = "ProtocolRagChunkSet")]
[JsonSerializable(typeof(ProtocolStats), TypeInfoPropertyName = "ProtocolStats")]
[JsonSerializable(typeof(ProtocolVersionsResult), TypeInfoPropertyName = "ProtocolVersionsResult")]
[JsonSerializable(typeof(EntityTypesResult), TypeInfoPropertyName = "EntityTypesResult")]
[JsonSerializable(typeof(BuildOrderResult), TypeInfoPropertyName = "BuildOrderResult")]
[JsonSerializable(typeof(ProtocolGraph), TypeInfoPropertyName = "ProtocolGraph")]
[JsonSerializable(typeof(ModelCacheBuildResult), TypeInfoPropertyName = "ModelCacheBuildResult")]
internal sealed partial class CliJsonContext : JsonSerializerContext;
