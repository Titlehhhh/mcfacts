using System;
using System.IO;
using System.Linq;
using MinecraftData;

namespace McFacts.Tests;

public class DataRootTests
{
    private const string PcDataPaths = "{\"pc\":{\"1.16.2\":{\"protocol\":\"pc/1.16.2\",\"version\":\"pc/1.16.2\"}}}";

    private static string NewTempRoot() =>
        Path.Combine(Path.GetTempPath(), "mcfacts-tests", Guid.NewGuid().ToString("N"));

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
    public void RelativePathResolvesAgainstTheGivenBaseDirectory()
    {
        using var checkout = new CheckoutFixture();
        var parent = Path.GetDirectoryName(checkout.Root)!;
        var name = Path.GetFileName(checkout.Root);

        Assert.NotEqual(parent, Environment.CurrentDirectory);

        var root = DataRoot.Resolve(name, null, parent);

        Assert.Equal(Path.GetFullPath(checkout.Root), root.CheckoutRoot.Value);
        Assert.True(Path.IsPathFullyQualified(root.DataPath.Value));
    }

    [Fact]
    public void RelativePathWithoutABaseDirectoryIsADataError()
    {
        var exception = Assert.Throws<ProtocolDataException>(
            () => DataRoot.Resolve("some-relative-checkout", null));

        Assert.Contains("is a relative path", exception.Message, StringComparison.Ordinal);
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
    public void DataFolderWithDifferentCasingIsRecognised()
    {
        var root = NewTempRoot();
        var dataPath = Path.Combine(root, "Data");
        Directory.CreateDirectory(dataPath);
        File.WriteAllText(Path.Combine(dataPath, "dataPaths.json"), PcDataPaths);

        try
        {
            var resolved = DataRoot.Resolve(root, null);

            Assert.Equal(dataPath, resolved.DataPath.Value);
            Assert.Single(resolved.DataPaths.ReadDataPaths());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DataPathsFileWithDifferentCasingIsRead()
    {
        using var checkout = new CheckoutFixture();
        var dataPath = checkout.DataPath;
        File.WriteAllText(Path.Combine(dataPath, "DataPaths.Json"), PcDataPaths);

        try
        {
            var resolved = DataRoot.Resolve(checkout.Root, null);

            Assert.Single(resolved.DataPaths.ReadDataPaths());
        }
        finally
        {
            File.Delete(Path.Combine(dataPath, "DataPaths.Json"));
        }
    }

    [Fact]
    public void DataFolderThatIsAFileIsADataErrorNotAMissingFolder()
    {
        var root = NewTempRoot();
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "data"), "not a folder");

        try
        {
            var exception = Assert.Throws<ProtocolDataException>(
                () => DataRoot.Resolve(root, null));

            Assert.Contains("failed to list the data folder", exception.Message, StringComparison.Ordinal);
            Assert.NotNull(exception.InnerException);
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

        var firstCatalog = ProtoCore.ProtocolLoader.LoadCatalog(firstRoot, 0, int.MaxValue);
        var secondCatalog = ProtoCore.ProtocolLoader.LoadCatalog(secondRoot, 0, int.MaxValue);

        Assert.Equal([700], firstCatalog.Protocols.Keys.ToArray());
        Assert.Equal([701], secondCatalog.Protocols.Keys.ToArray());
    }

    [Fact]
    public void EditedDataPathsIsVisibleToTheSameRoot()
    {
        using var checkout = new CheckoutFixture().WithPcVersions(700, "1.16.2");
        var root = DataRoot.Resolve(checkout.Root, null);

        var before = ProtoCore.ProtocolLoader.LoadCatalog(root, 0, int.MaxValue);
        Assert.Equal([700], before.Protocols.Keys.ToArray());

        checkout.WithPcVersions(701, "1.16.3");
        File.SetLastWriteTimeUtc(
            Path.Combine(checkout.DataPath, "dataPaths.json"),
            DateTime.UtcNow.AddMinutes(1));

        var after = ProtoCore.ProtocolLoader.LoadCatalog(root, 0, int.MaxValue);

        Assert.Equal([701], after.Protocols.Keys.ToArray());
    }

    [Fact]
    public void EditingOneRootDoesNotAffectAnotherRoot()
    {
        using var first = new CheckoutFixture().WithPcVersions(700, "1.16.2");
        using var second = new CheckoutFixture().WithPcVersions(701, "1.16.2");
        var firstRoot = DataRoot.Resolve(first.Root, null);
        var secondRoot = DataRoot.Resolve(second.Root, null);

        Assert.Equal([700], ProtoCore.ProtocolLoader.LoadCatalog(firstRoot, 0, int.MaxValue).Protocols.Keys.ToArray());
        Assert.Equal([701], ProtoCore.ProtocolLoader.LoadCatalog(secondRoot, 0, int.MaxValue).Protocols.Keys.ToArray());

        first.WithPcVersions(702, "1.16.4");
        File.SetLastWriteTimeUtc(
            Path.Combine(first.DataPath, "dataPaths.json"),
            DateTime.UtcNow.AddMinutes(1));

        Assert.Equal([702], ProtoCore.ProtocolLoader.LoadCatalog(firstRoot, 0, int.MaxValue).Protocols.Keys.ToArray());
        Assert.Equal([701], ProtoCore.ProtocolLoader.LoadCatalog(secondRoot, 0, int.MaxValue).Protocols.Keys.ToArray());
    }
}
