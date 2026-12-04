using McFacts.Protocol.Complexity;

namespace McFacts.Tests;

/// <summary>
/// The complexity bands have to be ordered: a tier that no score can ever reach is a lie in the
/// stats output and in every tier label the graph and packet commands print.
/// </summary>
public class ComplexityThresholdTests
{
    [Fact]
    public void DefaultThresholdsAreMonotonic()
    {
        var thresholds = new ComplexityThresholds();

        Assert.True(thresholds.TinyComplexityThreshold < thresholds.EasyComplexityThreshold);
        Assert.True(thresholds.EasyComplexityThreshold < thresholds.HeavyComplexityThreshold);
    }

    [Fact]
    public void EveryTierIsReachableWithDefaultThresholds()
    {
        var thresholds = new ComplexityThresholds();
        var tiers = new[]
        {
            thresholds.Classify(0),
            thresholds.Classify(thresholds.TinyComplexityThreshold + 1),
            thresholds.Classify(thresholds.EasyComplexityThreshold + 1),
            thresholds.Classify(thresholds.HeavyComplexityThreshold + 1),
        };

        Assert.Equal(
            new[] { ComplexityTier.Tiny, ComplexityTier.Easy, ComplexityTier.Medium, ComplexityTier.Heavy },
            tiers);
    }

    [Theory]
    [InlineData(0, ComplexityTier.Tiny)]
    [InlineData(22, ComplexityTier.Tiny)]
    [InlineData(23, ComplexityTier.Easy)]
    [InlineData(35, ComplexityTier.Easy)]
    [InlineData(36, ComplexityTier.Medium)]
    [InlineData(50, ComplexityTier.Medium)]
    [InlineData(51, ComplexityTier.Heavy)]
    public void ClassifyUsesAscendingBands(int score, ComplexityTier expected)
    {
        Assert.Equal(expected, new ComplexityThresholds().Classify(score));
    }
}
