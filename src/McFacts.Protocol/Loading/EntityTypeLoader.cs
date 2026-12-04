using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using MinecraftData;
using ProtoCore;

namespace McFacts.Protocol.Loading;

public sealed record EntityTypeEntry(
    int Id,
    string Name,
    string? DisplayName,
    string? Kind,
    string? Category,
    double? Width,
    double? Height);

public sealed record EntityTypesResult(
    int ProtocolVersion,
    string[] MinecraftVersions,
    string Source,
    int Count,
    EntityTypeEntry[] Entities);

public static class EntityTypeLoader
{
    private const string RegistryFile = "entities.json";

    public static EntityTypesResult Load(
        ProtocolCatalog catalog,
        DataRoot dataRoot,
        int protocolVersion,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!catalog.Protocols.TryGetValue(protocolVersion, out var entry) || entry.EntitySources.Count == 0)
            throw new ProtocolNotFoundException(
                $"No Java data version with protocol {protocolVersion} has an entity type registry.");

        if (entry.EntitySources.Count > 1)
        {
            throw new ProtocolDataException(
                $"Protocol {protocolVersion} maps to more than one entity type registry: {string.Join(", ", entry.EntitySources)}.");
        }

        var source = entry.EntitySources.Min!;
        var registryPath = dataRoot.DataPath / source / RegistryFile;
        var entries = Parse(File.ReadAllText(registryPath.Value), source);
        var matching = entries
            .Where(e => string.IsNullOrWhiteSpace(filter) || e.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var versions = entry.EntityMinecraftVersions.ToList();
        versions.Sort(StringComparer.Ordinal);
        return new EntityTypesResult(protocolVersion, versions.ToArray(), source, matching.Length, matching);
    }

    private static EntityTypeEntry[] Parse(string json, string source)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new ProtocolDataException($"The entity type registry of {source} is not a JSON array.");

        var entries = new List<EntityTypeEntry>();
        var seen = new HashSet<int>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            if (!element.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number
                || !element.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String)
            {
                throw new ProtocolDataException($"An entity type in {source} has no numeric id or no name.");
            }

            var entry = new EntityTypeEntry(
                id.GetInt32(),
                name.GetString()!,
                Text(element, "displayName"),
                Text(element, "type"),
                Text(element, "category"),
                Number(element, "width"),
                Number(element, "height"));
            if (!seen.Add(entry.Id))
                throw new ProtocolDataException($"Entity type id {entry.Id} appears twice in {source}.");

            entries.Add(entry);
        }

        entries.Sort((a, b) => a.Id.CompareTo(b.Id));
        return entries.ToArray();
    }

    private static string? Text(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? Number(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;
}
