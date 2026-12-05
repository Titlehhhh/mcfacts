using McFacts.Protocol;

namespace McFacts.Tests;

public class NamespaceMatchingTests
{
    [Fact]
    public void ExactNamespaceMatches()
    {
        Assert.True(ProtodefTypeFacts.MatchesNamespace("play.toClient", "play.toClient", null));
    }

    [Fact]
    public void ChildNamespaceMatchesItsParent()
    {
        Assert.True(ProtodefTypeFacts.MatchesNamespace("play.toClient", "play", null));
    }

    [Fact]
    public void SiblingWithTheSamePrefixDoesNotMatch()
    {
        Assert.False(ProtodefTypeFacts.MatchesNamespace("playx.toClient", "play", null));
    }

    [Fact]
    public void DirectionIsMatchedAsAWholeSegment()
    {
        Assert.True(ProtodefTypeFacts.MatchesNamespace("play.toClient", null, "toClient"));
        Assert.False(ProtodefTypeFacts.MatchesNamespace("play.toClientx", null, "toClient"));
    }
}
