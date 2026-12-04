using System;
using System.IO;

namespace McFacts.Tests;

/// <summary>
/// A throwaway <c>minecraft-data</c> checkout on disk: a root folder with a <c>data/</c> child,
/// an optional <c>dataPaths.json</c>, and per-version <c>version.json</c> files.
/// </summary>
internal sealed class CheckoutFixture : IDisposable
{
    internal CheckoutFixture()
    {
        Root = Path.Combine(
            Path.GetTempPath(),
            "mcfacts-tests",
            Guid.NewGuid().ToString("N"));

        DataPath = Path.Combine(Root, "data");
        Directory.CreateDirectory(DataPath);
    }

    internal string Root { get; }

    internal string DataPath { get; }

    /// <summary>Writes <c>dataPaths.json</c> with one PC entry per given version name.</summary>
    internal CheckoutFixture WithPcVersions(params string[] minecraftVersions) =>
        WithPcVersions(700, minecraftVersions);

    /// <summary>Writes <c>dataPaths.json</c> with one PC entry per given version name.</summary>
    internal CheckoutFixture WithPcVersions(int firstProtocol, params string[] minecraftVersions)
    {
        var entries = new System.Collections.Generic.List<string>();
        foreach (var minecraftVersion in minecraftVersions)
        {
            var directory = Path.Combine(DataPath, "pc", minecraftVersion);
            Directory.CreateDirectory(directory);

            var protocol = firstProtocol + entries.Count;
            File.WriteAllText(
                Path.Combine(directory, "version.json"),
                $"{{\"minecraftVersion\":\"{minecraftVersion}\",\"version\":{protocol}}}");

            entries.Add(
                $"\"{minecraftVersion}\":{{\"protocol\":\"pc/{minecraftVersion}\",\"version\":\"pc/{minecraftVersion}\"}}");
        }

        File.WriteAllText(
            Path.Combine(DataPath, "dataPaths.json"),
            "{\"pc\":{" + string.Join(",", entries) + "}}");

        return this;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
