using System.Collections.Generic;
using System.IO;
using McFacts.Protocol.Queries;
using McFacts.Protocol.Repository;
using ProtoCore;
using TruePath;

namespace McFacts.Tests;

public class ProtocolCatalogQueryServiceTests
{
    [Fact]
    public void VersionsReportTheLoadedRangeNotTheRequestedRange()
    {
        var catalog = new ProtocolCatalog();
        catalog.Protocols[735] = ProtocolInfo(735, "1.16");
        catalog.Protocols[751] = ProtocolInfo(751, "1.16.2");

        var result = new ProtocolCatalogQueryService(catalog, new ProtocolRange(735, 777)).GetVersions();

        Assert.Equal(2, result.Count);
        Assert.Equal(735, result.From);
        Assert.Equal(751, result.To);
    }

    private static ProtocolInfo ProtocolInfo(int version, string minecraftVersion) =>
        new(
            version,
            AbsolutePath.Create(Path.GetFullPath("protocol.json")),
            null,
            new SortedSet<string> { minecraftVersion });
}
