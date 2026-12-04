using System;
using System.Threading;
using McFacts.Protocol.Loading;
using MinecraftData;

namespace McFacts.Tests;

/// <summary>
/// The loaders are synchronous, so the only honest cancellation is the one checked before the
/// expensive work starts. A token that is already cancelled must stop the load immediately, not
/// after every <c>protocol.json</c> has been parsed.
/// </summary>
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
            () => ProtocolDataLoader.LoadCatalog(new ProtocolDataOptions(), dataRoot, cancelled));

        Assert.Throws<OperationCanceledException>(
            () => ProtocolDataLoader.BuildModelCache(new ProtocolDataOptions(), dataRoot, cancelled));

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
