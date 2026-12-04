using System;
using System.IO;
using System.Linq;
using MinecraftData;

namespace McFacts.Tests;

/// <summary>
/// <see cref="DataRoot.Resolve"/> is the only place that knows how a checkout is found: the
/// command-line value beats the environment variable, the path may be relative, and a folder is
/// only a checkout when it has <c>data/</c>.
/// </summary>
public class DataRootTests
{
    [Fact]
    public void CliValueWinsOverEnvironment()
    {
        using var fromCli = new CheckoutFixture();
        using var fromEnvironment = new CheckoutFixture();

        var root = DataRoot.Resolve(fromCli.Root, fromEnvironment.Root);

        Assert.Equal(Path.GetFullPath(fromCli.Root), root.CheckoutRoot.Value);
        Assert.Equal(Path.Combine(Path.GetFullPath(fromCli.Root), "data"), root.DataPath.Value);
    }

    [Fact]
    public void FallsBackToEnvironmentWhenCliIsBlank()
    {
        using var fromEnvironment = new CheckoutFixture();

        var root = DataRoot.Resolve("  ", fromEnvironment.Root);

        Assert.Equal(Path.GetFullPath(fromEnvironment.Root), root.CheckoutRoot.Value);
    }

    [Fact]
    public void RelativePathIsMadeAbsolute()
    {
        using var checkout = new CheckoutFixture();
        var parent = Path.GetDirectoryName(checkout.Root)!;
        var name = Path.GetFileName(checkout.Root);
        var previous = Environment.CurrentDirectory;

        try
        {
            Environment.CurrentDirectory = parent;
            var root = DataRoot.Resolve(name, null);

            Assert.Equal(Path.GetFullPath(checkout.Root), root.CheckoutRoot.Value);
            Assert.True(Path.IsPathFullyQualified(root.DataPath.Value));
        }
        finally
        {
            Environment.CurrentDirectory = previous;
        }
    }

    [Fact]
    public void MissingRootIsADataError()
    {
        var missing = Path.Combine(Path.GetTempPath(), "mcfacts-tests", Guid.NewGuid().ToString("N"));

        var exception = Assert.Throws<ProtocolDataException>(
            () => DataRoot.Resolve(missing, null));

        Assert.Contains("does not exist", exception.Message);
    }

    [Fact]
    public void RootWithoutDataFolderIsADataError()
    {
        var root = Path.Combine(Path.GetTempPath(), "mcfacts-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var exception = Assert.Throws<ProtocolDataException>(
                () => DataRoot.Resolve(root, null));

            Assert.Contains("no 'data' folder", exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void NothingConfiguredIsADataError()
    {
        var exception = Assert.Throws<ProtocolDataException>(
            () => DataRoot.Resolve(null, null));

        Assert.Equal("no data root configured", exception.Message);
    }

    [Fact]
    public void TwoRootsInOneProcessDoNotInterfere()
    {
        using var first = new CheckoutFixture().WithPcVersions(700, "1.16.2");
        using var second = new CheckoutFixture().WithPcVersions(701, "1.16.3");

        var firstRoot = DataRoot.Resolve(first.Root, null);
        var secondRoot = DataRoot.Resolve(second.Root, null);

        Assert.NotEqual(firstRoot.DataPath.Value, secondRoot.DataPath.Value);

        // Each root reads its own dataPaths.json: 700 versus 701.
        var firstCatalog = ProtoCore.ProtocolLoader.LoadCatalog(firstRoot, 0, int.MaxValue);
        var secondCatalog = ProtoCore.ProtocolLoader.LoadCatalog(secondRoot, 0, int.MaxValue);

        Assert.Equal([700], firstCatalog.Protocols.Keys.ToArray());
        Assert.Equal([701], secondCatalog.Protocols.Keys.ToArray());
    }
}
