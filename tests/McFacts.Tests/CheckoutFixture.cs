using System;
using System.IO;

namespace McFacts.Tests;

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

    internal CheckoutFixture WithPcVersions(params string[] minecraftVersions) =>
        WithPcVersions(700, minecraftVersions);

    internal CheckoutFixture WithProtocol(string minecraftVersion, string protocolJson)
    {
        var directory = Path.Combine(DataPath, "pc", minecraftVersion);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "protocol.json"), protocolJson);
        return this;
    }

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
