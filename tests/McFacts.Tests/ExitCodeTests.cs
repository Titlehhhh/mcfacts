using System;
using System.Collections.Generic;
using System.IO;
using McFacts.Cli;
using McFacts.Protocol.Loading;
using MinecraftData;
using ProtoCore;

namespace McFacts.Tests;

public class ExitCodeTests
{
    public static TheoryData<Exception, int> Cases => new()
    {
        { new ProtocolValidationException("problems"), 5 },
        { new ProtocolNotFoundException("missing"), 3 },
        { new ProtocolDataException("unreadable"), 4 },
        { new ProtocolLoadException("failed", new InvalidDataException("inner")), 4 },
        { new InvalidOptionValueException("bad value"), 2 },
        { new InvalidOperationException("invariant"), 1 },
        { new KeyNotFoundException("key"), 1 },
        { new ArgumentException("argument"), 1 },
        { new IOException("io"), 1 }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void DomainExceptionsMapToTheirExitCode(Exception exception, int expected)
    {
        Assert.Equal(expected, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void ProtocolLoadExceptionIsADataErrorNotAnInternalInvariant()
    {
        var exception = new ProtocolLoadException("failed", new InvalidDataException("inner"));

        Assert.IsAssignableFrom<ProtocolDataException>(exception);
        Assert.Equal(CliApplication.LoadError, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void UnreadableDataPathsIsADataError()
    {
        using var checkout = new CheckoutFixture();
        File.WriteAllText(Path.Combine(checkout.DataPath, "dataPaths.json"), "{ not json");
        var dataRoot = DataRoot.Resolve(checkout.Root, null);

        var exception = Assert.ThrowsAny<ProtocolDataException>(
            () => ProtocolDataLoader.LoadRepository(new ProtocolDataOptions(), dataRoot));

        Assert.Equal(CliApplication.LoadError, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void UnreadableVersionFileIsADataError()
    {
        using var checkout = new CheckoutFixture().WithPcVersions("1.16.2");
        File.Delete(Path.Combine(checkout.DataPath, "pc", "1.16.2", "version.json"));
        var dataRoot = DataRoot.Resolve(checkout.Root, null);

        var exception = Assert.ThrowsAny<ProtocolDataException>(
            () => ProtocolDataLoader.LoadRepository(new ProtocolDataOptions(), dataRoot));

        Assert.Equal(CliApplication.LoadError, CliApplication.ExitCodeFor(exception));
    }
}
