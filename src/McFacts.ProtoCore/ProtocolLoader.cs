using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using MinecraftData;
using Protodef;
using TruePath;

namespace ProtoCore;

public static class ProtocolLoader
{
    private const int MaxParseDegree = 8;

    public static ProtocolCatalog LoadCatalog(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        CancellationToken cancellationToken = default) =>
        ProtocolCatalog.Create(dataRoot, minVersion, maxVersion, cancellationToken);

    public static void ParseInto(
        ProtocolCatalog catalog,
        DataRoot dataRoot,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
    {
        var files = GroupByProtocolFile(catalog.Protocols.Values);

        var parsed = ParseProtocolFiles(files, dataRoot, maxDegreeOfParallelism, cancellationToken);

        for (var index = 0; index < files.Count; index++)
        {
            foreach (var info in files[index].Entries)
                catalog.AttachParsedProtocol(info, parsed[index]!);
        }
    }

    public static ProtocolValidationResult ValidateProtocols(
        DataRoot dataRoot,
        int minVersion,
        int maxVersion,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken = default)
    {
        var catalog = LoadCatalog(dataRoot, minVersion, maxVersion, cancellationToken);
        var files = GroupByProtocolFile(catalog.Protocols.Values);

        var parsed = ParseProtocolFiles(files, dataRoot, maxDegreeOfParallelism, cancellationToken);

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

    private static ProtodefProtocol?[] ParseProtocolFiles(
        IReadOnlyList<ProtocolFile> files,
        DataRoot dataRoot,
        int maxDegreeOfParallelism,
        CancellationToken cancellationToken)
    {
        var parsed = new ProtodefProtocol?[files.Count];
        var errors = new Exception?[files.Count];

        var parallelOptions = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Clamp(maxDegreeOfParallelism, 1, MaxParseDegree)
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

        var details = new List<string>(failures.Count * 2);
        foreach (var (file, error) in failures)
            details.AddRange(DescribeFailure(file, error, dataRoot));

        var summary =
            $"{failures.Count} protocol file(s) failed to deserialize: " +
            string.Join(", ", failures.Select(failure =>
                failure.File.Path.RelativeTo(dataRoot.DataPath)));

        var causes = new AggregateException(failures.Select(failure => failure.Error));
        throw new ProtocolLoadException(summary, details, causes);
    }

    private static IEnumerable<string> DescribeFailure(
        ProtocolFile file,
        Exception error,
        DataRoot dataRoot)
    {
        yield return $"Deserialize error in protocol {file.Path.RelativeTo(dataRoot.DataPath)}";
        yield return error.Message;
    }

    private static ProtodefProtocol DeserializeProtocol(AbsolutePath path)
    {
        var json = File.ReadAllText(path.Value);
        return ProtodefProtocol.Deserialize(json, path.Value);
    }
}
