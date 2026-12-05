using System;
using System.Threading;
using McFacts.Protocol.Loading;
using MinecraftData;

namespace McFacts.Tests;

public class CancellationTests
{
    [Fact]
    public void AlreadyCancelledTokenStopsBeforeReadingTheData()
    {
        using var checkout = new CheckoutFixture().WithPcVersions("1.16.2");
        var dataRoot = DataRoot.Resolve(checkout.Root, null);
        var cancelled = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(
            () => ProtocolDataLoader.LoadRepository(new ProtocolDataOptions(), dataRoot, cancelled));

        Assert.Throws<OperationCanceledException>(
            () => ProtoCore.ProtocolLoader.LoadCatalog(dataRoot, 0, int.MaxValue, cancelled));

        Assert.Throws<OperationCanceledException>(
            () => ProtocolDataLoader.Validate(new ProtocolDataOptions(), dataRoot, cancelled));
    }

    [Fact]
    public void CatalogueLoopChecksTheToken()
    {
        using var checkout = new CheckoutFixture().WithPcVersions("1.16.2");
        var dataRoot = DataRoot.Resolve(checkout.Root, null);
        var cancelled = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(
            () => ProtoCore.ProtocolLoader.LoadCatalog(dataRoot, 0, int.MaxValue, cancelled));
    }
}
