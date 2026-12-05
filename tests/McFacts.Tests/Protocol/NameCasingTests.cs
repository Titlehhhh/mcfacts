using System.Globalization;
using McFacts.Protocol.Repository;

namespace McFacts.Tests;

[Collection(ProcessGlobalsCollection.Name)]
public class NameCasingTests
{
    [Theory]
    [InlineData("packet_teams", "PacketTeams")]
    [InlineData("MovementFlags", "MovementFlags")]
    [InlineData("my_u8", "MyU8")]
    [InlineData("XMLHttpRequest", "XMLHttpRequest")]
    [InlineData("entityMetadataLoop", "EntityMetadataLoop")]
    [InlineData("1.21.4", "1.21.4")]
    public void PascalizeMatchesHumanizer(string input, string expected)
    {
        Assert.Equal(expected, input.Pascalize());
    }

    [Theory]
    [InlineData("packet_teams", "packet_teams")]
    [InlineData("MovementFlags", "movement_flags")]
    [InlineData("my_u8", "my_u8")]
    [InlineData("XMLHttpRequest", "xml_http_request")]
    [InlineData("entityMetadataLoop", "entity_metadata_loop")]
    [InlineData("1.21.4", "1.21.4")]
    public void UnderscoreMatchesHumanizer(string input, string expected)
    {
        Assert.Equal(expected, input.Underscore());
    }

    [Fact]
    public void CasingIgnoresCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            Assert.Equal("ItemNames", "item_names".Pascalize());
            Assert.Equal("item_names", "ItemNames".Underscore());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
