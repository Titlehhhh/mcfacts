using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using MinecraftData;
using Protodef;
using TruePath;

namespace ProtoCore;

/// <summary>
/// Outcome of a data-integrity run over a protocol range: how many unique
/// <c>protocol.json</c> files were checked and every problem found, already formatted for
/// stderr.
/// </summary>
public sealed record ProtocolValidationResult(
    int ProtocolFileCount,
    IReadOnlyList<string> Problems);

public static class ProtocolLoader
{
    /// <summary>
    /// Upper bound on how many <c>protocol.json</c> files are read and parsed at once. Parsing is
    /// CPU-bound, so the core count is the useful limit; the cap only keeps the degree sane on
    /// machines that report a very high processor count.
    /// </summary>
    private const int MaxParseDegree = 8;

    /// <summary>
    /// Reads the version catalogue only: <c>dataPaths.json</c> plus each entry's
    /// <c>version.json</c>, filtered to the requested protocol range. No <c>protocol.json</c>
    /// is read, so this is the cheap path for commands that only need the version list.
    /// </summary>
    public static ProtocolCatalog LoadCatalog(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default) =>
        ProtocolCatalog.Create(dataRoot, minVersion, maxVersion, cancellationToken);

    public static ProtocolCatalog LoadProtocols(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default)
    {
        var catalog = LoadCatalog(dataRoot, minVersion, maxVersion, cancellationToken);
        ParseInto(catalog, dataRoot, cancellationToken);
        return catalog;
    }

    /// <summary>
    /// Parses every in-range <c>protocol.json</c> and attaches the result to the catalogue
    /// entries of an already built <paramref name="catalog"/>.
    /// </summary>
    /// <remarks>
    /// This is the half of <see cref="LoadProtocols"/> that actually reads the protocol files. It
    /// is exposed so that a caller which already has the catalogue (for example to look for a
    /// precomputed model) can skip re-reading <c>dataPaths.json</c> and every
    /// <c>version.json</c>.
    /// </remarks>
    public static void ParseInto(
        ProtocolCatalog catalog,
        DataRoot dataRoot,
        CancellationToken cancellationToken = default)
    {
        // Several protocol numbers can share one protocol.json (751, 753 and 754 all read
        // pc/1.16.2/protocol.json), so each unique file is parsed once and the resulting
        // protocol object is attached to every entry that references it. The protocol is only
        // read afterwards, so sharing the instance is safe.
        var files = GroupByProtocolFile(catalog.Protocols.Values);

        var parsed = ParseProtocolFiles(files, dataRoot, cancellationToken);

        // The entries are walked in protocol-number order so the attached instances stay
        // deterministic. Data validation is deliberately not part of this path: it checks the
        // integrity of the minecraft-data checkout rather than the request, and no command needs
        // its answer. `mcfacts validate` runs it on demand.
        for (var index = 0; index < files.Count; index++)
        {
            foreach (var info in files[index].Entries)
                catalog.AttachParsedProtocol(info, parsed[index]!);
        }
    }

    /// <summary>
    /// Parses every <c>protocol.json</c> in the range and runs <see cref="ProtocolValidator"/>
    /// over the entries of each file, in protocol-number order. Nothing is attached to the
    /// catalogue and no repository is built: this is the <c>mcfacts validate</c> path.
    /// </summary>
    public static ProtocolValidationResult ValidateProtocols(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default)
    {
        var catalog = LoadCatalog(dataRoot, minVersion, maxVersion, cancellationToken);
        var files = GroupByProtocolFile(catalog.Protocols.Values);

        var parsed = ParseProtocolFiles(files, dataRoot, cancellationToken);

        var problems = new List<string>();
        for (var index = 0; index < files.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var protocol = parsed[index]!;
            foreach (var info in files[index].Entries)
                problems.AddRange(ProtocolValidator.FindProblems(protocol, info, dataRoot));
        }

        return new ProtocolValidationResult(files.Count, problems);
    }

    /// <summary>
    /// Reads and parses the given <c>protocol.json</c> files and returns their protocols in the
    /// same order. Unreadable or unparsable files are reported on stderr and fail the load.
    /// </summary>
    private static ProtodefProtocol?[] ParseProtocolFiles(
        IReadOnlyList<ProtocolFile> files,
        DataRoot dataRoot,
        CancellationToken cancellationToken)
    {
        var parsed = new ProtodefProtocol?[files.Count];
        var errors = new Exception?[files.Count];

        // The files are independent: reading and parsing them concurrently does not touch any
        // mutable loader state, and the results land in per-file slots, so the assignment below
        // stays deterministic. The token cancels the loop between files.
        var parallelOptions = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, MaxParseDegree)
        };

        Parallel.For(0, files.Count, parallelOptions, index =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                parsed[index] = DeserializeProtocol(files[index].Path);
            }
            catch (Exception exception)
            {
                errors[index] = exception;
            }
        });

        cancellationToken.ThrowIfCancellationRequested();

        ThrowIfAnyFileFailed(files, errors, dataRoot);

        return parsed;
    }

    /// <summary>
    /// One <c>protocol.json</c> and every catalogue entry that points at it, in protocol-number
    /// order.
    /// </summary>
    private sealed record ProtocolFile(AbsolutePath Path, List<ProtocolInfo> Entries);

    private static List<ProtocolFile> GroupByProtocolFile(IEnumerable<ProtocolInfo> entries)
    {
        var files = new List<ProtocolFile>();
        var indexByPath = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            var key = entry.Path.Value;
            if (!indexByPath.TryGetValue(key, out var index))
            {
                index = files.Count;
                indexByPath.Add(key, index);
                files.Add(new ProtocolFile(entry.Path, new List<ProtocolInfo>()));
            }

            files[index].Entries.Add(entry);
        }

        return files;
    }

    private static void ThrowIfAnyFileFailed(
        IReadOnlyList<ProtocolFile> files,
        Exception?[] errors,
        DataRoot dataRoot)
    {
        List<(ProtocolFile File, Exception Error)>? failures = null;

        for (var index = 0; index < files.Count; index++)
        {
            if (errors[index] is { } error)
                (failures ??= new()).Add((files[index], error));
        }

        if (failures is null)
            return;

        // Diagnostics belong on stderr; stdout carries the requested payload only.
        foreach (var (file, error) in failures)
        {
            Console.Error.WriteLine(
                $"Deserialize error in protocol {file.Path.RelativeTo(dataRoot.DataPath)}");
            Console.Error.WriteLine(error.Message);
        }

        throw new ProtocolLoadException(
            $"{failures.Count} protocol file(s) failed to deserialize: " +
            string.Join(", ", failures.Select(failure =>
                failure.File.Path.RelativeTo(dataRoot.DataPath))),
            failures[0].Error);
    }

    private static ProtodefProtocol DeserializeProtocol(AbsolutePath path)
    {
        var json = File.ReadAllText(path.Value);
        return ProtodefProtocol.Deserialize(json, path.Value);
    }
}
